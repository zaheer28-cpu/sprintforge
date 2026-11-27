using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SprintForge.Application.Common.Exceptions;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Application.DTOs;
using SprintForge.Domain.Entities;
using SprintForge.Domain.Enums;

namespace SprintForge.Application.Services;

public interface IWorkspaceService
{
    Task<IReadOnlyList<WorkspaceDto>> GetMyWorkspacesAsync(CancellationToken cancellationToken = default);
    Task<WorkspaceDto> CreateWorkspaceAsync(CreateWorkspaceRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WorkspaceMemberDto>> GetMembersAsync(Guid workspaceId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WorkspaceInvitationDto>> GetPendingInvitationsAsync(Guid workspaceId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WorkspaceInvitationDto>> GetMyInvitationsAsync(CancellationToken cancellationToken = default);
    Task<WorkspaceInvitationDto> InviteMemberAsync(Guid workspaceId, InviteMemberRequest request, CancellationToken cancellationToken = default);
    Task<WorkspaceDto> AcceptInvitationAsync(string token, CancellationToken cancellationToken = default);
    Task<WorkspaceMemberDto> UpdateMemberRoleAsync(Guid workspaceId, Guid targetUserId, UpdateMemberRoleRequest request, CancellationToken cancellationToken = default);
}

public class WorkspaceService : IWorkspaceService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICacheService _cache;
    private readonly IValidator<CreateWorkspaceRequest> _createValidator;
    private readonly IValidator<InviteMemberRequest> _inviteValidator;
    private readonly IValidator<UpdateMemberRoleRequest> _roleValidator;

    public WorkspaceService(
        IAppDbContext db,
        ITenantContext tenant,
        ICacheService cache,
        IValidator<CreateWorkspaceRequest> createValidator,
        IValidator<InviteMemberRequest> inviteValidator,
        IValidator<UpdateMemberRoleRequest> roleValidator)
    {
        _db = db;
        _tenant = tenant;
        _cache = cache;
        _createValidator = createValidator;
        _inviteValidator = inviteValidator;
        _roleValidator = roleValidator;
    }

    public async Task<IReadOnlyList<WorkspaceDto>> GetMyWorkspacesAsync(CancellationToken cancellationToken = default)
    {
        var userId = _tenant.UserId ?? throw new UnauthorizedException();

        var memberships = await _db.WorkspaceMemberships
            .IgnoreQueryFilters()
            .Where(m => m.UserId == userId)
            .Include(m => m.Workspace)
            .OrderBy(m => m.JoinedAt)
            .ToListAsync(cancellationToken);

        var workspaceIds = memberships.Select(m => m.WorkspaceId).ToList();

        var memberCounts = await _db.WorkspaceMemberships
            .IgnoreQueryFilters()
            .Where(m => workspaceIds.Contains(m.WorkspaceId))
            .GroupBy(m => m.WorkspaceId)
            .Select(g => new { WorkspaceId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.WorkspaceId, x => x.Count, cancellationToken);

        var projectCounts = await _db.Projects
            .IgnoreQueryFilters()
            .Where(p => workspaceIds.Contains(p.WorkspaceId) && !p.IsArchived)
            .GroupBy(p => p.WorkspaceId)
            .Select(g => new { WorkspaceId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.WorkspaceId, x => x.Count, cancellationToken);

        return memberships.Select(m => new WorkspaceDto(
            m.Workspace.Id,
            m.Workspace.Name,
            m.Workspace.Slug,
            m.Workspace.Description,
            m.Role.ToString(),
            memberCounts.GetValueOrDefault(m.WorkspaceId, 1),
            projectCounts.GetValueOrDefault(m.WorkspaceId, 0),
            m.Workspace.CreatedAt)).ToList();
    }

    public async Task<WorkspaceDto> CreateWorkspaceAsync(CreateWorkspaceRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.ToDictionary());
        }

        var userId = _tenant.UserId ?? throw new UnauthorizedException();

        var baseSlug = Slugify(request.Name);
        var slug = baseSlug;
        var suffix = 1;
        while (await _db.Workspaces.AnyAsync(w => w.Slug == slug, cancellationToken))
        {
            slug = $"{baseSlug}-{suffix++}";
        }

        var workspace = new Workspace
        {
            Name = request.Name.Trim(),
            Slug = slug,
            Description = request.Description?.Trim()
        };
        _db.Workspaces.Add(workspace);

        var membership = new WorkspaceMembership
        {
            WorkspaceId = workspace.Id,
            UserId = userId,
            Role = WorkspaceRole.Admin
        };
        _db.WorkspaceMemberships.Add(membership);

        await _db.SaveChangesAsync(cancellationToken);

        return new WorkspaceDto(
            workspace.Id,
            workspace.Name,
            workspace.Slug,
            workspace.Description,
            WorkspaceRole.Admin.ToString(),
            1,
            0,
            workspace.CreatedAt);
    }

    public async Task<IReadOnlyList<WorkspaceMemberDto>> GetMembersAsync(Guid workspaceId, CancellationToken cancellationToken = default)
    {
        EnsureWorkspaceAccess(workspaceId);

        var cacheKey = $"ws:{workspaceId}:members";
        var cached = await _cache.GetAsync<List<WorkspaceMemberDto>>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var members = await _db.WorkspaceMemberships
            .Where(m => m.WorkspaceId == workspaceId)
            .Include(m => m.User)
            .OrderBy(m => m.Role)
            .ThenBy(m => m.User.FullName)
            .Select(m => new WorkspaceMemberDto(
                m.UserId,
                m.User.Email,
                m.User.FullName,
                m.User.AvatarColor,
                m.Role.ToString(),
                m.JoinedAt))
            .ToListAsync(cancellationToken);

        await _cache.SetAsync(cacheKey, members, TimeSpan.FromMinutes(5), cancellationToken);
        return members;
    }

    public async Task<IReadOnlyList<WorkspaceInvitationDto>> GetPendingInvitationsAsync(Guid workspaceId, CancellationToken cancellationToken = default)
    {
        EnsureWorkspaceAccess(workspaceId);

        return await _db.WorkspaceInvitations
            .Where(i => i.WorkspaceId == workspaceId && i.Status == InvitationStatus.Pending && i.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new WorkspaceInvitationDto(
                i.Id,
                i.WorkspaceId,
                i.Email,
                i.Role.ToString(),
                i.Token,
                i.Status.ToString(),
                i.ExpiresAt,
                i.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WorkspaceInvitationDto>> GetMyInvitationsAsync(CancellationToken cancellationToken = default)
    {
        var email = _tenant.UserEmail?.ToLowerInvariant() ?? throw new UnauthorizedException();

        return await _db.WorkspaceInvitations
            .IgnoreQueryFilters()
            .Where(i => i.Email == email && i.Status == InvitationStatus.Pending && i.ExpiresAt > DateTime.UtcNow)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new WorkspaceInvitationDto(
                i.Id,
                i.WorkspaceId,
                i.Email,
                i.Role.ToString(),
                i.Token,
                i.Status.ToString(),
                i.ExpiresAt,
                i.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<WorkspaceInvitationDto> InviteMemberAsync(Guid workspaceId, InviteMemberRequest request, CancellationToken cancellationToken = default)
    {
        EnsureWorkspaceAccess(workspaceId);
        var inviterId = _tenant.UserId ?? throw new UnauthorizedException();

        var validation = await _inviteValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.ToDictionary());
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var role = Enum.Parse<WorkspaceRole>(request.Role, ignoreCase: true);

        var alreadyMember = await _db.WorkspaceMemberships
            .IgnoreQueryFilters()
            .AnyAsync(m => m.WorkspaceId == workspaceId && m.User.Email == normalizedEmail, cancellationToken);

        if (alreadyMember)
        {
            throw new ConflictException($"User '{normalizedEmail}' is already a member of this workspace.");
        }

        var existingInvite = await _db.WorkspaceInvitations
            .FirstOrDefaultAsync(i => i.WorkspaceId == workspaceId && i.Email == normalizedEmail && i.Status == InvitationStatus.Pending, cancellationToken);

        if (existingInvite is not null)
        {
            existingInvite.Role = role;
            existingInvite.ExpiresAt = DateTime.UtcNow.AddDays(7);
            existingInvite.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);

            return MapInvitation(existingInvite);
        }

        var invitation = new WorkspaceInvitation
        {
            WorkspaceId = workspaceId,
            Email = normalizedEmail,
            Role = role,
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant(),
            InvitedByUserId = inviterId,
            Status = InvitationStatus.Pending,
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        };

        _db.WorkspaceInvitations.Add(invitation);
        await _db.SaveChangesAsync(cancellationToken);

        return MapInvitation(invitation);
    }

    public async Task<WorkspaceDto> AcceptInvitationAsync(string token, CancellationToken cancellationToken = default)
    {
        var userId = _tenant.UserId ?? throw new UnauthorizedException();
        var userEmail = _tenant.UserEmail?.ToLowerInvariant() ?? throw new UnauthorizedException();

        var invitation = await _db.WorkspaceInvitations
            .IgnoreQueryFilters()
            .Include(i => i.Workspace)
            .FirstOrDefaultAsync(i => i.Token == token.Trim(), cancellationToken)
            ?? throw new NotFoundException("Invitation not found.");

        if (invitation.Status != InvitationStatus.Pending || invitation.ExpiresAt <= DateTime.UtcNow)
        {
            throw new ConflictException("Invitation is no longer valid or has expired.");
        }

        if (!string.Equals(invitation.Email, userEmail, StringComparison.OrdinalIgnoreCase))
        {
            throw new ForbiddenException("This invitation belongs to a different email address.");
        }

        var exists = await _db.WorkspaceMemberships
            .IgnoreQueryFilters()
            .AnyAsync(m => m.WorkspaceId == invitation.WorkspaceId && m.UserId == userId, cancellationToken);

        if (!exists)
        {
            _db.WorkspaceMemberships.Add(new WorkspaceMembership
            {
                WorkspaceId = invitation.WorkspaceId,
                UserId = userId,
                Role = invitation.Role
            });
        }

        invitation.Status = InvitationStatus.Accepted;
        invitation.AcceptedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        await _cache.RemoveAsync($"ws:{invitation.WorkspaceId}:members", cancellationToken);

        var memberCount = await _db.WorkspaceMemberships.IgnoreQueryFilters().CountAsync(m => m.WorkspaceId == invitation.WorkspaceId, cancellationToken);
        var projectCount = await _db.Projects.IgnoreQueryFilters().CountAsync(p => p.WorkspaceId == invitation.WorkspaceId && !p.IsArchived, cancellationToken);

        return new WorkspaceDto(
            invitation.Workspace.Id,
            invitation.Workspace.Name,
            invitation.Workspace.Slug,
            invitation.Workspace.Description,
            invitation.Role.ToString(),
            memberCount,
            projectCount,
            invitation.Workspace.CreatedAt);
    }

    public async Task<WorkspaceMemberDto> UpdateMemberRoleAsync(Guid workspaceId, Guid targetUserId, UpdateMemberRoleRequest request, CancellationToken cancellationToken = default)
    {
        EnsureWorkspaceAccess(workspaceId);

        var validation = await _roleValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.ToDictionary());
        }

        var newRole = Enum.Parse<WorkspaceRole>(request.Role, ignoreCase: true);

        var membership = await _db.WorkspaceMemberships
            .Include(m => m.User)
            .FirstOrDefaultAsync(m => m.WorkspaceId == workspaceId && m.UserId == targetUserId, cancellationToken)
            ?? throw new NotFoundException("Workspace member not found.");

        if (membership.Role == WorkspaceRole.Admin && newRole != WorkspaceRole.Admin)
        {
            var adminCount = await _db.WorkspaceMemberships
                .CountAsync(m => m.WorkspaceId == workspaceId && m.Role == WorkspaceRole.Admin, cancellationToken);
            if (adminCount <= 1)
            {
                throw new ConflictException("Workspace must retain at least one Admin.");
            }
        }

        membership.Role = newRole;
        membership.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        await _cache.RemoveAsync($"ws:{workspaceId}:members", cancellationToken);

        return new WorkspaceMemberDto(
            membership.UserId,
            membership.User.Email,
            membership.User.FullName,
            membership.User.AvatarColor,
            membership.Role.ToString(),
            membership.JoinedAt);
    }

    private void EnsureWorkspaceAccess(Guid workspaceId)
    {
        if (!_tenant.HasWorkspace || _tenant.WorkspaceId != workspaceId)
        {
            throw new ForbiddenException("Access denied for this workspace. Switch to the target workspace first.");
        }
    }

    private static WorkspaceInvitationDto MapInvitation(WorkspaceInvitation i) =>
        new(i.Id, i.WorkspaceId, i.Email, i.Role.ToString(), i.Token, i.Status.ToString(), i.ExpiresAt, i.CreatedAt);

    private static string Slugify(string value)
    {
        var slug = Regex.Replace(value.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        return string.IsNullOrWhiteSpace(slug) ? "workspace" : slug[..Math.Min(slug.Length, 48)];
    }
}
