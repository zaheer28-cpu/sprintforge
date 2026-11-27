namespace SprintForge.Application.DTOs;

public record ProjectDto(
    Guid Id,
    Guid WorkspaceId,
    string Name,
    string Key,
    string? Description,
    string? GitHubRepository,
    int NextIssueNumber,
    int OpenIssuesCount,
    int DoneIssuesCount,
    DateTime CreatedAt);

public record CreateProjectRequest(
    string Name,
    string Key,
    string? Description = null,
    string? GitHubRepository = null);

public record UpdateProjectRequest(
    string Name,
    string? Description = null,
    string? GitHubRepository = null);

public record SprintDto(
    Guid Id,
    Guid ProjectId,
    string Name,
    string? Goal,
    string Status,
    DateTime? StartDate,
    DateTime? EndDate,
    int TotalIssues,
    int CompletedIssues,
    int TotalStoryPoints,
    int CompletedStoryPoints);

public record CreateSprintRequest(
    string Name,
    string? Goal = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

public record CompleteSprintRequest(Guid? MoveUnfinishedToSprintId = null);
