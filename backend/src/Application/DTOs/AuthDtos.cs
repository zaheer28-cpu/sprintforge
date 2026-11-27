namespace SprintForge.Application.DTOs;

public record RegisterRequest(
    string Email,
    string Password,
    string FullName,
    string? WorkspaceName = null,
    string? InviteToken = null);

public record LoginRequest(string Email, string Password);

public record AuthResponse(
    string AccessToken,
    DateTime ExpiresAt,
    UserProfileDto User);

public record AuthResult(
    AuthResponse Response,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt);

public record UserProfileDto(
    Guid Id,
    string Email,
    string FullName,
    string AvatarColor,
    Guid ActiveWorkspaceId,
    string Role,
    List<UserWorkspaceDto> Workspaces);

public record UserWorkspaceDto(
    Guid WorkspaceId,
    string Name,
    string Slug,
    string Role);

public record UserSummaryDto(
    Guid Id,
    string Email,
    string FullName,
    string AvatarColor);
