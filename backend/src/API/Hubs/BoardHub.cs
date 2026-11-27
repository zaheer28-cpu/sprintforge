using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Application.DTOs;

namespace SprintForge.API.Hubs;

[Authorize]
public class BoardHub : Hub
{
    private readonly IAppDbContext _db;

    public BoardHub(IAppDbContext db)
    {
        _db = db;
    }

    public override async Task OnConnectedAsync()
    {
        var workspaceClaim = Context.User?.FindFirstValue("workspace_id");
        var userIdClaim = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);

        if (Guid.TryParse(workspaceClaim, out var workspaceId) && Guid.TryParse(userIdClaim, out var userId))
        {
            var isMember = await _db.WorkspaceMemberships
                .IgnoreQueryFilters()
                .AnyAsync(m => m.WorkspaceId == workspaceId && m.UserId == userId);

            if (!isMember)
            {
                Context.Abort();
                return;
            }

            await Groups.AddToGroupAsync(Context.ConnectionId, WorkspaceGroup(workspaceId));
        }

        await base.OnConnectedAsync();
    }

    public async Task JoinProjectBoard(Guid projectId)
    {
        var workspaceClaim = Context.User?.FindFirstValue("workspace_id");
        var userIdClaim = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(workspaceClaim, out var workspaceId) || !Guid.TryParse(userIdClaim, out var userId))
        {
            throw new HubException("Unauthorized connection.");
        }

        var hasProjectAccess = await _db.Projects
            .IgnoreQueryFilters()
            .AnyAsync(p =>
                p.Id == projectId &&
                p.WorkspaceId == workspaceId &&
                !p.IsArchived &&
                _db.WorkspaceMemberships.IgnoreQueryFilters().Any(m => m.WorkspaceId == workspaceId && m.UserId == userId));

        if (!hasProjectAccess)
        {
            throw new HubException("Access denied: project does not belong to your active workspace.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, ProjectGroup(projectId));
    }

    public async Task LeaveProjectBoard(Guid projectId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, ProjectGroup(projectId));
    }

    public static string ProjectGroup(Guid projectId) => $"project:{projectId}";
    public static string WorkspaceGroup(Guid workspaceId) => $"workspace:{workspaceId}";
}

public class SignalRBoardNotifier : IBoardNotifier
{
    private readonly IHubContext<BoardHub> _hubContext;

    public SignalRBoardNotifier(IHubContext<BoardHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task NotifyIssueCreatedAsync(Guid workspaceId, Guid projectId, IssueDto issue, CancellationToken cancellationToken = default)
        => _hubContext.Clients.Group(BoardHub.ProjectGroup(projectId)).SendAsync("IssueCreated", issue, cancellationToken);

    public Task NotifyIssueUpdatedAsync(Guid workspaceId, Guid projectId, IssueDto issue, CancellationToken cancellationToken = default)
        => _hubContext.Clients.Group(BoardHub.ProjectGroup(projectId)).SendAsync("IssueUpdated", issue, cancellationToken);

    public Task NotifyIssueMovedAsync(Guid workspaceId, Guid projectId, IssueMovedEventDto payload, CancellationToken cancellationToken = default)
        => _hubContext.Clients.Group(BoardHub.ProjectGroup(projectId)).SendAsync("IssueMoved", payload, cancellationToken);

    public Task NotifyIssueDeletedAsync(Guid workspaceId, Guid projectId, Guid issueId, string issueKey, CancellationToken cancellationToken = default)
        => _hubContext.Clients.Group(BoardHub.ProjectGroup(projectId)).SendAsync("IssueDeleted", new { issueId, issueKey, projectId }, cancellationToken);

    public Task NotifyCommentAddedAsync(Guid workspaceId, Guid projectId, IssueCommentDto comment, CancellationToken cancellationToken = default)
        => _hubContext.Clients.Group(BoardHub.ProjectGroup(projectId)).SendAsync("CommentAdded", comment, cancellationToken);

    public Task NotifySprintUpdatedAsync(Guid workspaceId, Guid projectId, SprintDto sprint, CancellationToken cancellationToken = default)
        => _hubContext.Clients.Group(BoardHub.ProjectGroup(projectId)).SendAsync("SprintUpdated", sprint, cancellationToken);

    public Task NotifyWorkspaceAsync(Guid workspaceId, BoardNotificationDto notification, CancellationToken cancellationToken = default)
        => _hubContext.Clients.Group(BoardHub.WorkspaceGroup(workspaceId)).SendAsync("NotificationReceived", notification, cancellationToken);
}
