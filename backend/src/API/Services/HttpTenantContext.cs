using SprintForge.Application.Common.Interfaces;
using SprintForge.Domain.Enums;

namespace SprintForge.API.Services;

public class HttpTenantContext : ITenantContext
{
    public Guid? UserId { get; private set; }
    public string? UserEmail { get; private set; }
    public string? UserName { get; private set; }
    public Guid WorkspaceId { get; private set; }
    public bool HasWorkspace { get; private set; }
    public WorkspaceRole? Role { get; private set; }

    public void SetContext(Guid userId, string email, string fullName, Guid workspaceId, WorkspaceRole role)
    {
        UserId = userId;
        UserEmail = email;
        UserName = fullName;
        WorkspaceId = workspaceId;
        HasWorkspace = workspaceId != Guid.Empty;
        Role = role;
    }

    public void Clear()
    {
        UserId = null;
        UserEmail = null;
        UserName = null;
        WorkspaceId = Guid.Empty;
        HasWorkspace = false;
        Role = null;
    }
}
