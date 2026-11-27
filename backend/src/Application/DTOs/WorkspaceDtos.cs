namespace SprintForge.Application.DTOs;

public record WorkspaceDto(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    string MyRole,
    int MemberCount,
    int ProjectCount,
    DateTime CreatedAt);

public record CreateWorkspaceRequest(
    string Name,
    string? Description = null);

public record InviteMemberRequest(
    string Email,
    string Role = "Developer");

public record WorkspaceInvitationDto(
    Guid Id,
    Guid WorkspaceId,
    string Email,
    string Role,
    string Token,
    string Status,
    DateTime ExpiresAt,
    DateTime CreatedAt);

public record AcceptInvitationRequest(string Token);

public record WorkspaceMemberDto(
    Guid UserId,
    string Email,
    string FullName,
    string AvatarColor,
    string Role,
    DateTime JoinedAt);

public record UpdateMemberRoleRequest(string Role);
