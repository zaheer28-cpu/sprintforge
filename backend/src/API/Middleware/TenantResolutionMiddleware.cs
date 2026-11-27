using System.Security.Claims;
using SprintForge.Application.Common.Exceptions;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Domain.Enums;

namespace SprintForge.API.Middleware;

public class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;

    public TenantResolutionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext)
    {
        tenantContext.Clear();

        if (context.User.Identity?.IsAuthenticated == true)
        {
            var userIdStr = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            var email = context.User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
            var name = context.User.FindFirstValue(ClaimTypes.Name) ?? string.Empty;
            var workspaceIdStr = context.User.FindFirstValue("workspace_id");
            var roleStr = context.User.FindFirstValue(ClaimTypes.Role);

            if (Guid.TryParse(userIdStr, out var userId) &&
                Guid.TryParse(workspaceIdStr, out var workspaceId) &&
                Enum.TryParse<WorkspaceRole>(roleStr, ignoreCase: true, out var role))
            {
                if (context.Request.Headers.TryGetValue("X-Workspace-Id", out var headerWorkspaceId) &&
                    Guid.TryParse(headerWorkspaceId.FirstOrDefault(), out var requestedWorkspaceId) &&
                    requestedWorkspaceId != workspaceId)
                {
                    throw new ForbiddenException(
                        "X-Workspace-Id does not match the active workspace token. Call POST /api/auth/switch-workspace/{workspaceId} first.");
                }

                tenantContext.SetContext(userId, email, name, workspaceId, role);
            }
        }

        await _next(context);
    }
}
