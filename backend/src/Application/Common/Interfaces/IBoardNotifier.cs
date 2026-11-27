using SprintForge.Application.DTOs;

namespace SprintForge.Application.Common.Interfaces;

public interface IBoardNotifier
{
    Task NotifyIssueCreatedAsync(Guid workspaceId, Guid projectId, IssueDto issue, CancellationToken cancellationToken = default);
    Task NotifyIssueUpdatedAsync(Guid workspaceId, Guid projectId, IssueDto issue, CancellationToken cancellationToken = default);
    Task NotifyIssueMovedAsync(Guid workspaceId, Guid projectId, IssueMovedEventDto payload, CancellationToken cancellationToken = default);
    Task NotifyIssueDeletedAsync(Guid workspaceId, Guid projectId, Guid issueId, string issueKey, CancellationToken cancellationToken = default);
    Task NotifyCommentAddedAsync(Guid workspaceId, Guid projectId, IssueCommentDto comment, CancellationToken cancellationToken = default);
    Task NotifySprintUpdatedAsync(Guid workspaceId, Guid projectId, SprintDto sprint, CancellationToken cancellationToken = default);
    Task NotifyWorkspaceAsync(Guid workspaceId, BoardNotificationDto notification, CancellationToken cancellationToken = default);
}
