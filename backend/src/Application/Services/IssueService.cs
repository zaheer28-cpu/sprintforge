using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SprintForge.Application.Common.Exceptions;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Application.Common.Models;
using SprintForge.Application.DTOs;
using SprintForge.Domain.Entities;
using SprintForge.Domain.Enums;

namespace SprintForge.Application.Services;

public interface IIssueService
{
    Task<(PagedResult<IssueDto> Result, bool CacheHit)> GetProjectIssuesAsync(Guid projectId, IssueFilterQuery filter, CancellationToken cancellationToken = default);
    Task<IssueDetailDto> GetIssueByIdAsync(Guid issueId, CancellationToken cancellationToken = default);
    Task<IssueDto> CreateIssueAsync(Guid projectId, CreateIssueRequest request, CancellationToken cancellationToken = default);
    Task<IssueDto> UpdateIssueAsync(Guid issueId, UpdateIssueRequest request, CancellationToken cancellationToken = default);
    Task<IssueDto> UpdateIssueStatusAsync(Guid issueId, UpdateIssueStatusRequest request, CancellationToken cancellationToken = default);
    Task DeleteIssueAsync(Guid issueId, CancellationToken cancellationToken = default);
    Task<IssueCommentDto> AddCommentAsync(Guid issueId, CreateCommentRequest request, CancellationToken cancellationToken = default);
}

public class IssueService : IIssueService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICacheService _cache;
    private readonly IBoardNotifier _notifier;
    private readonly IValidator<CreateIssueRequest> _createValidator;
    private readonly IValidator<UpdateIssueRequest> _updateValidator;
    private readonly IValidator<UpdateIssueStatusRequest> _statusValidator;
    private readonly IValidator<CreateCommentRequest> _commentValidator;

    public IssueService(
        IAppDbContext db,
        ITenantContext tenant,
        ICacheService cache,
        IBoardNotifier notifier,
        IValidator<CreateIssueRequest> createValidator,
        IValidator<UpdateIssueRequest> updateValidator,
        IValidator<UpdateIssueStatusRequest> statusValidator,
        IValidator<CreateCommentRequest> commentValidator)
    {
        _db = db;
        _tenant = tenant;
        _cache = cache;
        _notifier = notifier;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _statusValidator = statusValidator;
        _commentValidator = commentValidator;
    }

    public async Task<(PagedResult<IssueDto> Result, bool CacheHit)> GetProjectIssuesAsync(
        Guid projectId,
        IssueFilterQuery filter,
        CancellationToken cancellationToken = default)
    {
        var workspaceId = _tenant.WorkspaceId;
        var projectExists = await _db.Projects
            .AnyAsync(p => p.Id == projectId && p.WorkspaceId == workspaceId && !p.IsArchived, cancellationToken);

        if (!projectExists)
        {
            throw new NotFoundException($"Project '{projectId}' was not found in the active workspace.");
        }

        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var sortBy = (filter.SortBy ?? "position").Trim().ToLowerInvariant();
        var sortDir = string.Equals(filter.SortDir, "desc", StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";

        var version = await _cache.GetVersionAsync($"proj:{projectId}:ver", cancellationToken);
        var cacheKey =
            $"ws:{workspaceId}:proj:{projectId}:v{version}:issues:" +
            $"s={filter.Status ?? ""}:a={filter.AssigneeId?.ToString() ?? ""}:" +
            $"p={filter.Priority ?? ""}:t={filter.Type ?? ""}:sp={filter.SprintId?.ToString() ?? ""}:" +
            $"bl={filter.BacklogOnly?.ToString() ?? ""}:q={filter.Search?.Trim().ToLowerInvariant() ?? ""}:" +
            $"sort={sortBy}:{sortDir}:pg={page}:{pageSize}";

        var cached = await _cache.GetAsync<PagedResult<IssueDto>>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return (cached, true);
        }

        var query = _db.Issues
            .AsNoTracking()
            .Include(i => i.Project)
            .Include(i => i.Sprint)
            .Include(i => i.Reporter)
            .Include(i => i.Assignee)
            .Include(i => i.Comments)
            .Where(i => i.ProjectId == projectId && i.WorkspaceId == workspaceId);

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            var statuses = filter.Status
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => Enum.TryParse<IssueStatus>(s, true, out var parsed)
                    ? parsed
                    : throw new ValidationAppException("status", $"Invalid status filter '{s}'."))
                .ToList();
            query = query.Where(i => statuses.Contains(i.Status));
        }

        if (filter.AssigneeId.HasValue)
        {
            query = query.Where(i => i.AssigneeId == filter.AssigneeId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Priority))
        {
            if (!Enum.TryParse<IssuePriority>(filter.Priority, true, out var priority))
            {
                throw new ValidationAppException("priority", $"Invalid priority filter '{filter.Priority}'.");
            }
            query = query.Where(i => i.Priority == priority);
        }

        if (!string.IsNullOrWhiteSpace(filter.Type))
        {
            if (!Enum.TryParse<IssueType>(filter.Type, true, out var issueType))
            {
                throw new ValidationAppException("type", $"Invalid type filter '{filter.Type}'.");
            }
            query = query.Where(i => i.Type == issueType);
        }

        if (filter.BacklogOnly == true)
        {
            query = query.Where(i => i.SprintId == null);
        }
        else if (filter.SprintId.HasValue)
        {
            query = query.Where(i => i.SprintId == filter.SprintId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(i =>
                i.IssueKey.ToLower().Contains(term) ||
                i.Title.ToLower().Contains(term) ||
                (i.Description != null && i.Description.ToLower().Contains(term)));
        }

        var isDesc = sortDir == "desc";
        query = sortBy switch
        {
            "priority" => isDesc ? query.OrderByDescending(i => i.Priority).ThenBy(i => i.Position) : query.OrderBy(i => i.Priority).ThenBy(i => i.Position),
            "createdat" => isDesc ? query.OrderByDescending(i => i.CreatedAt) : query.OrderBy(i => i.CreatedAt),
            "updatedat" => isDesc ? query.OrderByDescending(i => i.UpdatedAt) : query.OrderBy(i => i.UpdatedAt),
            "issuenumber" => isDesc ? query.OrderByDescending(i => i.IssueNumber) : query.OrderBy(i => i.IssueNumber),
            "title" => isDesc ? query.OrderByDescending(i => i.Title) : query.OrderBy(i => i.Title),
            _ => isDesc ? query.OrderByDescending(i => i.Position).ThenByDescending(i => i.CreatedAt) : query.OrderBy(i => i.Position).ThenBy(i => i.CreatedAt)
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var result = new PagedResult<IssueDto>
        {
            Items = items.Select(MapIssueDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };

        await _cache.SetAsync(cacheKey, result, TimeSpan.FromMinutes(2), cancellationToken);
        return (result, false);
    }

    public async Task<IssueDetailDto> GetIssueByIdAsync(Guid issueId, CancellationToken cancellationToken = default)
    {
        var workspaceId = _tenant.WorkspaceId;
        var issue = await _db.Issues
            .AsNoTracking()
            .Include(i => i.Project)
            .Include(i => i.Sprint)
            .Include(i => i.Reporter)
            .Include(i => i.Assignee)
            .Include(i => i.Comments).ThenInclude(c => c.Author)
            .Include(i => i.Activities)
            .FirstOrDefaultAsync(i => i.Id == issueId && i.WorkspaceId == workspaceId, cancellationToken)
            ?? throw new NotFoundException($"Issue '{issueId}' not found.");

        return new IssueDetailDto(
            issue.Id,
            issue.WorkspaceId,
            issue.ProjectId,
            issue.Project.Key,
            issue.SprintId,
            issue.Sprint?.Name,
            issue.IssueNumber,
            issue.IssueKey,
            issue.Title,
            issue.Description,
            issue.Status.ToString(),
            issue.Priority.ToString(),
            issue.Type.ToString(),
            issue.StoryPoints,
            issue.Labels,
            issue.Position,
            MapUser(issue.Reporter),
            issue.Assignee is null ? null : MapUser(issue.Assignee),
            issue.DueDate,
            issue.GitHubPrUrl,
            issue.CreatedAt,
            issue.UpdatedAt,
            issue.Comments.OrderBy(c => c.CreatedAt).Select(c => new IssueCommentDto(c.Id, c.IssueId, c.Body, MapUser(c.Author), c.CreatedAt)).ToList(),
            issue.Activities.OrderByDescending(a => a.CreatedAt).Select(a => new IssueActivityDto(a.Id, a.ActorName, a.Action, a.Details, a.CreatedAt)).ToList());
    }

    public async Task<IssueDto> CreateIssueAsync(Guid projectId, CreateIssueRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.ToDictionary());
        }

        var workspaceId = _tenant.WorkspaceId;
        var userId = _tenant.UserId ?? throw new UnauthorizedException();
        var userName = _tenant.UserName ?? "Team Member";

        var project = await _db.Projects
            .FirstOrDefaultAsync(p => p.Id == projectId && p.WorkspaceId == workspaceId && !p.IsArchived, cancellationToken)
            ?? throw new NotFoundException($"Project '{projectId}' not found.");

        if (request.SprintId.HasValue)
        {
            var validSprint = await _db.Sprints.AnyAsync(
                s => s.Id == request.SprintId.Value && s.ProjectId == projectId && s.WorkspaceId == workspaceId,
                cancellationToken);
            if (!validSprint)
            {
                throw new ValidationAppException("SprintId", "Sprint does not belong to this project.");
            }
        }

        if (request.AssigneeId.HasValue)
        {
            var validAssignee = await _db.WorkspaceMemberships
                .AnyAsync(m => m.WorkspaceId == workspaceId && m.UserId == request.AssigneeId.Value, cancellationToken);
            if (!validAssignee)
            {
                throw new ValidationAppException("AssigneeId", "Assignee must be a member of the active workspace.");
            }
        }

        var status = string.IsNullOrWhiteSpace(request.Status) ? IssueStatus.Todo : Enum.Parse<IssueStatus>(request.Status, true);
        var priority = string.IsNullOrWhiteSpace(request.Priority) ? IssuePriority.Medium : Enum.Parse<IssuePriority>(request.Priority, true);
        var type = string.IsNullOrWhiteSpace(request.Type) ? IssueType.Task : Enum.Parse<IssueType>(request.Type, true);

        var maxPos = await _db.Issues
            .Where(i => i.ProjectId == projectId && i.Status == status)
            .Select(i => (double?)i.Position)
            .MaxAsync(cancellationToken) ?? 0;

        var issueNumber = project.NextIssueNumber;
        project.NextIssueNumber += 1;

        var issue = new Issue
        {
            WorkspaceId = workspaceId,
            ProjectId = projectId,
            SprintId = request.SprintId,
            IssueNumber = issueNumber,
            IssueKey = $"{project.Key}-{issueNumber}",
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            Status = status,
            Priority = priority,
            Type = type,
            StoryPoints = request.StoryPoints,
            Labels = request.Labels?.Select(l => l.Trim()).Where(l => l.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? new List<string>(),
            Position = maxPos + 1000,
            ReporterId = userId,
            AssigneeId = request.AssigneeId,
            DueDate = request.DueDate?.ToUniversalTime()
        };

        _db.Issues.Add(issue);
        _db.IssueActivities.Add(new IssueActivity
        {
            WorkspaceId = workspaceId,
            IssueId = issue.Id,
            ActorId = userId,
            ActorName = userName,
            Action = "Created",
            Details = $"Created {issue.IssueKey} in {status}"
        });

        await _db.SaveChangesAsync(cancellationToken);
        await InvalidateProjectCachesAsync(workspaceId, projectId, cancellationToken);

        var dto = await LoadIssueDtoAsync(issue.Id, cancellationToken);
        await _notifier.NotifyIssueCreatedAsync(workspaceId, projectId, dto, cancellationToken);
        await _notifier.NotifyWorkspaceAsync(workspaceId, new BoardNotificationDto(
            "IssueCreated",
            $"New Issue {dto.IssueKey}",
            $"{userName} created {dto.IssueKey}: {dto.Title}",
            projectId,
            dto.Id,
            dto.IssueKey,
            DateTime.UtcNow), cancellationToken);

        return dto;
    }

    public async Task<IssueDto> UpdateIssueAsync(Guid issueId, UpdateIssueRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.ToDictionary());
        }

        var workspaceId = _tenant.WorkspaceId;
        var userId = _tenant.UserId ?? throw new UnauthorizedException();
        var userName = _tenant.UserName ?? "Team Member";

        var issue = await _db.Issues
            .FirstOrDefaultAsync(i => i.Id == issueId && i.WorkspaceId == workspaceId, cancellationToken)
            ?? throw new NotFoundException($"Issue '{issueId}' not found.");

        if (request.SprintId.HasValue)
        {
            var validSprint = await _db.Sprints.AnyAsync(
                s => s.Id == request.SprintId.Value && s.ProjectId == issue.ProjectId && s.WorkspaceId == workspaceId,
                cancellationToken);
            if (!validSprint)
            {
                throw new ValidationAppException("SprintId", "Sprint does not belong to this project.");
            }
        }

        if (request.AssigneeId.HasValue)
        {
            var validAssignee = await _db.WorkspaceMemberships
                .AnyAsync(m => m.WorkspaceId == workspaceId && m.UserId == request.AssigneeId.Value, cancellationToken);
            if (!validAssignee)
            {
                throw new ValidationAppException("AssigneeId", "Assignee must be a member of the active workspace.");
            }
        }

        var oldStatus = issue.Status;
        var newStatus = Enum.Parse<IssueStatus>(request.Status, true);

        issue.Title = request.Title.Trim();
        issue.Description = request.Description?.Trim();
        issue.Status = newStatus;
        issue.Priority = Enum.Parse<IssuePriority>(request.Priority, true);
        issue.Type = Enum.Parse<IssueType>(request.Type, true);
        issue.StoryPoints = request.StoryPoints;
        issue.Labels = request.Labels?.Select(l => l.Trim()).Where(l => l.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? new List<string>();
        issue.SprintId = request.SprintId;
        issue.AssigneeId = request.AssigneeId;
        issue.DueDate = request.DueDate?.ToUniversalTime();
        issue.UpdatedAt = DateTime.UtcNow;

        _db.IssueActivities.Add(new IssueActivity
        {
            WorkspaceId = workspaceId,
            IssueId = issue.Id,
            ActorId = userId,
            ActorName = userName,
            Action = oldStatus != newStatus ? "StatusChanged" : "Updated",
            Details = oldStatus != newStatus
                ? $"Updated issue and moved status {oldStatus} -> {newStatus}"
                : $"Updated {issue.IssueKey} details"
        });

        await _db.SaveChangesAsync(cancellationToken);
        await InvalidateProjectCachesAsync(workspaceId, issue.ProjectId, cancellationToken);

        var dto = await LoadIssueDtoAsync(issue.Id, cancellationToken);
        await _notifier.NotifyIssueUpdatedAsync(workspaceId, issue.ProjectId, dto, cancellationToken);
        return dto;
    }

    public async Task<IssueDto> UpdateIssueStatusAsync(Guid issueId, UpdateIssueStatusRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _statusValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.ToDictionary());
        }

        var workspaceId = _tenant.WorkspaceId;
        var userId = _tenant.UserId ?? throw new UnauthorizedException();
        var userName = _tenant.UserName ?? "Team Member";

        var issue = await _db.Issues
            .FirstOrDefaultAsync(i => i.Id == issueId && i.WorkspaceId == workspaceId, cancellationToken)
            ?? throw new NotFoundException($"Issue '{issueId}' not found.");

        var oldStatus = issue.Status;
        var newStatus = Enum.Parse<IssueStatus>(request.Status, true);

        if (request.SprintId.HasValue)
        {
            var validSprint = await _db.Sprints.AnyAsync(
                s => s.Id == request.SprintId.Value && s.ProjectId == issue.ProjectId && s.WorkspaceId == workspaceId,
                cancellationToken);
            if (!validSprint)
            {
                throw new ValidationAppException("SprintId", "Sprint does not belong to this project.");
            }
            issue.SprintId = request.SprintId.Value;
        }

        issue.Status = newStatus;
        if (request.Position.HasValue)
        {
            issue.Position = request.Position.Value;
        }
        else if (oldStatus != newStatus)
        {
            var maxPos = await _db.Issues
                .Where(i => i.ProjectId == issue.ProjectId && i.Status == newStatus && i.Id != issue.Id)
                .Select(i => (double?)i.Position)
                .MaxAsync(cancellationToken) ?? 0;
            issue.Position = maxPos + 1000;
        }
        issue.UpdatedAt = DateTime.UtcNow;

        if (oldStatus != newStatus)
        {
            _db.IssueActivities.Add(new IssueActivity
            {
                WorkspaceId = workspaceId,
                IssueId = issue.Id,
                ActorId = userId,
                ActorName = userName,
                Action = "StatusChanged",
                Details = $"Moved {issue.IssueKey} from {oldStatus} to {newStatus}"
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        await InvalidateProjectCachesAsync(workspaceId, issue.ProjectId, cancellationToken);

        var dto = await LoadIssueDtoAsync(issue.Id, cancellationToken);
        var movedPayload = new IssueMovedEventDto(
            issue.Id,
            issue.IssueKey,
            issue.ProjectId,
            oldStatus.ToString(),
            newStatus.ToString(),
            issue.Position,
            issue.SprintId,
            userName,
            DateTime.UtcNow);

        await _notifier.NotifyIssueMovedAsync(workspaceId, issue.ProjectId, movedPayload, cancellationToken);
        if (oldStatus != newStatus)
        {
            await _notifier.NotifyWorkspaceAsync(workspaceId, new BoardNotificationDto(
                "IssueMoved",
                $"{issue.IssueKey} -> {newStatus}",
                $"{userName} moved {issue.IssueKey} from {oldStatus} to {newStatus}",
                issue.ProjectId,
                issue.Id,
                issue.IssueKey,
                DateTime.UtcNow), cancellationToken);
        }

        return dto;
    }

    public async Task DeleteIssueAsync(Guid issueId, CancellationToken cancellationToken = default)
    {
        var workspaceId = _tenant.WorkspaceId;
        var issue = await _db.Issues
            .FirstOrDefaultAsync(i => i.Id == issueId && i.WorkspaceId == workspaceId, cancellationToken)
            ?? throw new NotFoundException($"Issue '{issueId}' not found.");

        var projectId = issue.ProjectId;
        var issueKey = issue.IssueKey;

        _db.Issues.Remove(issue);
        await _db.SaveChangesAsync(cancellationToken);
        await InvalidateProjectCachesAsync(workspaceId, projectId, cancellationToken);

        await _notifier.NotifyIssueDeletedAsync(workspaceId, projectId, issueId, issueKey, cancellationToken);
    }

    public async Task<IssueCommentDto> AddCommentAsync(Guid issueId, CreateCommentRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _commentValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.ToDictionary());
        }

        var workspaceId = _tenant.WorkspaceId;
        var userId = _tenant.UserId ?? throw new UnauthorizedException();
        var userName = _tenant.UserName ?? "Team Member";

        var issue = await _db.Issues
            .FirstOrDefaultAsync(i => i.Id == issueId && i.WorkspaceId == workspaceId, cancellationToken)
            ?? throw new NotFoundException($"Issue '{issueId}' not found.");

        var comment = new IssueComment
        {
            WorkspaceId = workspaceId,
            IssueId = issueId,
            AuthorId = userId,
            Body = request.Body.Trim()
        };

        _db.IssueComments.Add(comment);
        _db.IssueActivities.Add(new IssueActivity
        {
            WorkspaceId = workspaceId,
            IssueId = issueId,
            ActorId = userId,
            ActorName = userName,
            Action = "Commented",
            Details = "Added a comment"
        });

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.IncrementVersionAsync($"proj:{issue.ProjectId}:ver", cancellationToken);

        var saved = await _db.IssueComments
            .Include(c => c.Author)
            .FirstAsync(c => c.Id == comment.Id, cancellationToken);

        var dto = new IssueCommentDto(saved.Id, saved.IssueId, saved.Body, MapUser(saved.Author), saved.CreatedAt);
        await _notifier.NotifyCommentAddedAsync(workspaceId, issue.ProjectId, dto, cancellationToken);
        return dto;
    }

    private async Task<IssueDto> LoadIssueDtoAsync(Guid issueId, CancellationToken cancellationToken)
    {
        var issue = await _db.Issues
            .AsNoTracking()
            .Include(i => i.Project)
            .Include(i => i.Sprint)
            .Include(i => i.Reporter)
            .Include(i => i.Assignee)
            .Include(i => i.Comments)
            .FirstAsync(i => i.Id == issueId, cancellationToken);

        return MapIssueDto(issue);
    }

    private async Task InvalidateProjectCachesAsync(Guid workspaceId, Guid projectId, CancellationToken cancellationToken)
    {
        await _cache.IncrementVersionAsync($"proj:{projectId}:ver", cancellationToken);
        await _cache.RemoveAsync($"ws:{workspaceId}:projects", cancellationToken);
    }

    internal static IssueDto MapIssueDto(Issue i) =>
        new(
            i.Id,
            i.WorkspaceId,
            i.ProjectId,
            i.Project.Key,
            i.SprintId,
            i.Sprint?.Name,
            i.IssueNumber,
            i.IssueKey,
            i.Title,
            i.Description,
            i.Status.ToString(),
            i.Priority.ToString(),
            i.Type.ToString(),
            i.StoryPoints,
            i.Labels,
            i.Position,
            MapUser(i.Reporter),
            i.Assignee is null ? null : MapUser(i.Assignee),
            i.DueDate,
            i.GitHubPrUrl,
            i.Comments.Count,
            i.CreatedAt,
            i.UpdatedAt);

    private static UserSummaryDto MapUser(User u) =>
        new(u.Id, u.Email, u.FullName, u.AvatarColor);
}
