using System.Text.RegularExpressions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SprintForge.Application.Common.Exceptions;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Application.DTOs;
using SprintForge.Domain.Entities;
using SprintForge.Domain.Enums;

namespace SprintForge.Application.Services;

public interface IAuthService
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AuthResult> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AuthResult> RefreshTokenAsync(string refreshToken, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AuthResult> SwitchWorkspaceAsync(Guid userId, Guid workspaceId, string? ipAddress, CancellationToken cancellationToken = default);
    Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken = default);
    Task<UserProfileDto> GetCurrentUserAsync(Guid userId, Guid activeWorkspaceId, CancellationToken cancellationToken = default);
}

public class AuthService : IAuthService
{
    private static readonly string[] AvatarPalette =
    [
        "#6366f1", "#0ea5e9", "#10b981", "#f59e0b", "#ec4899", "#8b5cf6", "#14b8a6"
    ];

    private readonly IAppDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenGenerator _jwtGenerator;
    private readonly IValidator<RegisterRequest> _registerValidator;
    private readonly IValidator<LoginRequest> _loginValidator;

    public AuthService(
        IAppDbContext db,
        IPasswordHasher passwordHasher,
        IJwtTokenGenerator jwtGenerator,
        IValidator<RegisterRequest> registerValidator,
        IValidator<LoginRequest> loginValidator)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _jwtGenerator = jwtGenerator;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
    }

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var validation = await _registerValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.ToDictionary());
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var exists = await _db.Users.AnyAsync(u => u.Email == normalizedEmail, cancellationToken);
        if (exists)
        {
            throw new ConflictException($"An account with email '{normalizedEmail}' already exists.");
        }

        var user = new User
        {
            Email = normalizedEmail,
            FullName = request.FullName.Trim(),
            PasswordHash = _passwordHasher.Hash(request.Password),
            AvatarColor = AvatarPalette[Math.Abs(normalizedEmail.GetHashCode()) % AvatarPalette.Length]
        };
        _db.Users.Add(user);

        Guid activeWorkspaceId;
        WorkspaceRole activeRole;

        if (!string.IsNullOrWhiteSpace(request.InviteToken))
        {
            var invitation = await _db.WorkspaceInvitations
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(i => i.Token == request.InviteToken.Trim(), cancellationToken);

            if (invitation is null || invitation.Status != InvitationStatus.Pending || invitation.ExpiresAt <= DateTime.UtcNow)
            {
                throw new ValidationAppException("InviteToken", "Invitation token is invalid or has expired.");
            }

            if (!string.Equals(invitation.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase))
            {
                throw new ForbiddenException("This invitation was issued for a different email address.");
            }

            invitation.Status = InvitationStatus.Accepted;
            invitation.AcceptedAt = DateTime.UtcNow;

            var membership = new WorkspaceMembership
            {
                WorkspaceId = invitation.WorkspaceId,
                UserId = user.Id,
                Role = invitation.Role
            };
            _db.WorkspaceMemberships.Add(membership);

            activeWorkspaceId = invitation.WorkspaceId;
            activeRole = invitation.Role;
        }
        else
        {
            var workspaceName = string.IsNullOrWhiteSpace(request.WorkspaceName)
                ? $"{user.FullName}'s Workspace"
                : request.WorkspaceName.Trim();

            var baseSlug = Slugify(workspaceName);
            var slug = baseSlug;
            var suffix = 1;
            while (await _db.Workspaces.AnyAsync(w => w.Slug == slug, cancellationToken))
            {
                slug = $"{baseSlug}-{suffix++}";
            }

            var workspace = new Workspace
            {
                Name = workspaceName,
                Slug = slug,
                Description = "Default organization workspace"
            };
            _db.Workspaces.Add(workspace);

            var membership = new WorkspaceMembership
            {
                WorkspaceId = workspace.Id,
                UserId = user.Id,
                Role = WorkspaceRole.Admin
            };
            _db.WorkspaceMemberships.Add(membership);

            activeWorkspaceId = workspace.Id;
            activeRole = WorkspaceRole.Admin;
        }

        await _db.SaveChangesAsync(cancellationToken);

        return await IssueTokensForUserAsync(user, activeWorkspaceId, activeRole, Guid.NewGuid(), ipAddress, cancellationToken);
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var validation = await _loginValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.ToDictionary());
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (user is null || !user.IsActive || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedException("Invalid email or password.");
        }

        var memberships = await _db.WorkspaceMemberships
            .IgnoreQueryFilters()
            .Include(m => m.Workspace)
            .Where(m => m.UserId == user.Id)
            .OrderBy(m => m.JoinedAt)
            .ToListAsync(cancellationToken);

        if (memberships.Count == 0)
        {
            throw new ForbiddenException("Your account does not belong to any active workspace.");
        }

        var primary = memberships[0];
        return await IssueTokensForUserAsync(user, primary.WorkspaceId, primary.Role, Guid.NewGuid(), ipAddress, cancellationToken);
    }

    public async Task<AuthResult> RefreshTokenAsync(string refreshToken, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new UnauthorizedException("Refresh token is missing.");
        }

        var tokenHash = _jwtGenerator.HashToken(refreshToken);
        var existingToken = await _db.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);

        if (existingToken is null)
        {
            throw new UnauthorizedException("Invalid refresh token.");
        }

        // Reuse detection: if an already-revoked token is replayed, revoke the entire token family.
        if (existingToken.IsRevoked)
        {
            var familyTokens = await _db.RefreshTokens
                .Where(rt => rt.FamilyId == existingToken.FamilyId && rt.RevokedAt == null)
                .ToListAsync(cancellationToken);

            foreach (var active in familyTokens)
            {
                active.RevokedAt = DateTime.UtcNow;
                active.RevokedReason = "Token reuse detected - family revoked";
            }

            await _db.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedException("Refresh token reuse detected. Please log in again.");
        }

        if (existingToken.IsExpired)
        {
            throw new UnauthorizedException("Refresh token has expired.");
        }

        if (!existingToken.User.IsActive)
        {
            throw new UnauthorizedException("User account is disabled.");
        }

        var membership = await _db.WorkspaceMemberships
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == existingToken.UserId && m.WorkspaceId == existingToken.WorkspaceId, cancellationToken);

        if (membership is null)
        {
            membership = await _db.WorkspaceMemberships
                .IgnoreQueryFilters()
                .Where(m => m.UserId == existingToken.UserId)
                .OrderBy(m => m.JoinedAt)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new ForbiddenException("User has no workspace membership.");
        }

        var rawNewRefresh = _jwtGenerator.GenerateRefreshToken();
        var newHash = _jwtGenerator.HashToken(rawNewRefresh);
        var refreshExpires = DateTime.UtcNow.AddDays(7);

        existingToken.RevokedAt = DateTime.UtcNow;
        existingToken.RevokedReason = "Rotated";
        existingToken.ReplacedByTokenHash = newHash;

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = existingToken.UserId,
            WorkspaceId = membership.WorkspaceId,
            TokenHash = newHash,
            FamilyId = existingToken.FamilyId,
            ExpiresAt = refreshExpires,
            CreatedByIp = ipAddress
        });

        await _db.SaveChangesAsync(cancellationToken);

        var (accessToken, accessExpires) = _jwtGenerator.GenerateAccessToken(existingToken.User, membership.WorkspaceId, membership.Role);
        var profile = await BuildProfileAsync(existingToken.User, membership.WorkspaceId, membership.Role, cancellationToken);

        return new AuthResult(
            new AuthResponse(accessToken, accessExpires, profile),
            rawNewRefresh,
            refreshExpires);
    }

    public async Task<AuthResult> SwitchWorkspaceAsync(Guid userId, Guid workspaceId, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        var membership = await _db.WorkspaceMemberships
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == userId && m.WorkspaceId == workspaceId, cancellationToken)
            ?? throw new ForbiddenException("You are not a member of the target workspace.");

        return await IssueTokensForUserAsync(user, membership.WorkspaceId, membership.Role, Guid.NewGuid(), ipAddress, cancellationToken);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var tokenHash = _jwtGenerator.HashToken(refreshToken);
        var existing = await _db.RefreshTokens.FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);
        if (existing is null)
        {
            return;
        }

        var familyTokens = await _db.RefreshTokens
            .Where(rt => rt.FamilyId == existing.FamilyId && rt.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in familyTokens)
        {
            token.RevokedAt = DateTime.UtcNow;
            token.RevokedReason = "User logged out";
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<UserProfileDto> GetCurrentUserAsync(Guid userId, Guid activeWorkspaceId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        var membership = await _db.WorkspaceMemberships
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == userId && m.WorkspaceId == activeWorkspaceId, cancellationToken);

        if (membership is null)
        {
            membership = await _db.WorkspaceMemberships
                .IgnoreQueryFilters()
                .Where(m => m.UserId == userId)
                .OrderBy(m => m.JoinedAt)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new ForbiddenException("No active workspace membership.");
        }

        return await BuildProfileAsync(user, membership.WorkspaceId, membership.Role, cancellationToken);
    }

    private async Task<AuthResult> IssueTokensForUserAsync(
        User user,
        Guid workspaceId,
        WorkspaceRole role,
        Guid familyId,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var rawRefreshToken = _jwtGenerator.GenerateRefreshToken();
        var refreshHash = _jwtGenerator.HashToken(rawRefreshToken);
        var refreshExpires = DateTime.UtcNow.AddDays(7);

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            WorkspaceId = workspaceId,
            TokenHash = refreshHash,
            FamilyId = familyId,
            ExpiresAt = refreshExpires,
            CreatedByIp = ipAddress
        });

        await _db.SaveChangesAsync(cancellationToken);

        var (accessToken, accessExpires) = _jwtGenerator.GenerateAccessToken(user, workspaceId, role);
        var profile = await BuildProfileAsync(user, workspaceId, role, cancellationToken);

        return new AuthResult(
            new AuthResponse(accessToken, accessExpires, profile),
            rawRefreshToken,
            refreshExpires);
    }

    private async Task<UserProfileDto> BuildProfileAsync(
        User user,
        Guid activeWorkspaceId,
        WorkspaceRole activeRole,
        CancellationToken cancellationToken)
    {
        var workspaces = await _db.WorkspaceMemberships
            .IgnoreQueryFilters()
            .Where(m => m.UserId == user.Id)
            .OrderBy(m => m.JoinedAt)
            .Select(m => new UserWorkspaceDto(
                m.WorkspaceId,
                m.Workspace.Name,
                m.Workspace.Slug,
                m.Role.ToString()))
            .ToListAsync(cancellationToken);

        return new UserProfileDto(
            user.Id,
            user.Email,
            user.FullName,
            user.AvatarColor,
            activeWorkspaceId,
            activeRole.ToString(),
            workspaces);
    }

    private static string Slugify(string value)
    {
        var slug = Regex.Replace(value.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        return string.IsNullOrWhiteSpace(slug) ? "workspace" : slug[..Math.Min(slug.Length, 48)];
    }
}
