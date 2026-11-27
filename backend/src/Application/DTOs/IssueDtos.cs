namespace SprintForge.Application.DTOs;

public record IssueFilterQuery(
    string? Status = null,
    Guid? AssigneeId = null,
    string? Priority = null,
    string? Type = null,
    Guid? SprintId = null,
    bool? BacklogOnly = null,
    string? Search = null,
    string? SortBy = "position",
    string? SortDir = "asc",
    int Page = 1,
    int PageSize = 50);

public record IssueDto(
    Guid Id,
    Guid WorkspaceId,
    Guid ProjectId,
    string ProjectKey,
    Guid? SprintId,
    string? SprintName,
    int IssueNumber,
    string IssueKey,
    string Title,
    string? Description,
    string Status,
    string Priority,
    string Type,
    int? StoryPoints,
    List<string> Labels,
    double Position,
    UserSummaryDto Reporter,
    UserSummaryDto? Assignee,
    DateTime? DueDate,
    string? GitHubPrUrl,
    int CommentCount,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record IssueDetailDto(
    Guid Id,
    Guid WorkspaceId,
    Guid ProjectId,
    string ProjectKey,
    Guid? SprintId,
    string? SprintName,
    int IssueNumber,
    string IssueKey,
    string Title,
    string? Description,
    string Status,
    string Priority,
    string Type,
    int? StoryPoints,
    List<string> Labels,
    double Position,
    UserSummaryDto Reporter,
    UserSummaryDto? Assignee,
    DateTime? DueDate,
    string? GitHubPrUrl,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    List<IssueCommentDto> Comments,
    List<IssueActivityDto> Activities);

public record CreateIssueRequest(
    string Title,
    string? Description = null,
    string? Status = "Todo",
    string? Priority = "Medium",
    string? Type = "Task",
    int? StoryPoints = null,
    List<string>? Labels = null,
    Guid? SprintId = null,
    Guid? AssigneeId = null,
    DateTime? DueDate = null);

public record UpdateIssueRequest(
    string Title,
    string? Description,
    string Status,
    string Priority,
    string Type,
    int? StoryPoints,
    List<string>? Labels,
    Guid? SprintId,
    Guid? AssigneeId,
    DateTime? DueDate);

public record UpdateIssueStatusRequest(
    string Status,
    double? Position = null,
    Guid? SprintId = null);

public record CreateCommentRequest(string Body);

public record IssueCommentDto(
    Guid Id,
    Guid IssueId,
    string Body,
    UserSummaryDto Author,
    DateTime CreatedAt);

public record IssueActivityDto(
    Guid Id,
    string ActorName,
    string Action,
    string Details,
    DateTime CreatedAt);

public record IssueMovedEventDto(
    Guid IssueId,
    string IssueKey,
    Guid ProjectId,
    string OldStatus,
    string NewStatus,
    double Position,
    Guid? SprintId,
    string MovedBy,
    DateTime Timestamp);

public record BoardNotificationDto(
    string Type,
    string Title,
    string Message,
    Guid? ProjectId,
    Guid? IssueId,
    string? IssueKey,
    DateTime Timestamp);

public record GitHubWebhookResult(
    string EventType,
    int IssuesUpdated,
    List<string> UpdatedIssueKeys,
    string Message);
