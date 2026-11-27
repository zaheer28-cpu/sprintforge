using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SprintForge.Application.Common.Exceptions;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Application.DTOs;
using SprintForge.Domain.Entities;
using SprintForge.Domain.Enums;

namespace SprintForge.Application.Services;

public interface ISprintService
{
    Task<IReadOnlyList<SprintDto>> GetProjectSprintsAsync(Guid projectId, CancellationToken cancellationToken = default);
    Task<SprintDto> CreateSprintAsync(Guid projectId, CreateSprintRequest request, CancellationToken cancellationToken = default);
    Task<SprintDto> StartSprintAsync(Guid sprintId, CancellationToken cancellationToken = default);
    Task<SprintDto> CompleteSprintAsync(Guid sprintId, CompleteSprintRequest? request, CancellationToken cancellationToken = default);
}

public class SprintService : ISprintService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICacheService _cache;
    private readonly IBoardNotifier _notifier;
    private readonly IValidator<CreateSprintRequest> _createValidator;

    public SprintService(
        IAppDbContext db,
        ITenantContext tenant,
        ICacheService cache,
        IBoardNotifier notifier,
        IValidator<CreateSprintRequest> createValidator)
    {
        _db = db;
        _tenant = tenant;
        _cache = cache;
        _notifier = notifier;
        _createValidator = createValidator;
    }

    public async Task<IReadOnlyList<SprintDto>> GetProjectSprintsAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var workspaceId = _tenant.WorkspaceId;
        var projectExists = await _db.Projects.AnyAsync(p => p.Id == projectId && p.WorkspaceId == workspaceId && !p.IsArchived, cancellationToken);
        if (!projectExists)
        {
            throw new NotFoundException($"Project '{projectId}' not found.");
        }

        return await _db.Sprints
            .Where(s => s.ProjectId == projectId && s.WorkspaceId == workspaceId)
            .OrderByDescending(s => s.Status == SprintStatus.Active)
            .ThenByDescending(s => s.CreatedAt)
            .Select(s => new SprintDto(
                s.Id,
                s.ProjectId,
                s.Name,
                s.Goal,
                s.Status.ToString(),
                s.StartDate,
                s.EndDate,
                s.Issues.Count,
                s.Issues.Count(i => i.Status == IssueStatus.Done),
                s.Issues.Sum(i => i.StoryPoints ?? 0),
                s.Issues.Where(i => i.Status == IssueStatus.Done).Sum(i => i.StoryPoints ?? 0)))
            .ToListAsync(cancellationToken);
    }

    public async Task<SprintDto> CreateSprintAsync(Guid projectId, CreateSprintRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.ToDictionary());
        }

        var workspaceId = _tenant.WorkspaceId;
        var projectExists = await _db.Projects.AnyAsync(p => p.Id == projectId && p.WorkspaceId == workspaceId && !p.IsArchived, cancellationToken);
        if (!projectExists)
        {
            throw new NotFoundException($"Project '{projectId}' not found.");
        }

        var sprint = new Sprint
        {
            WorkspaceId = workspaceId,
            ProjectId = projectId,
            Name = request.Name.Trim(),
            Goal = request.Goal?.Trim(),
            Status = SprintStatus.Planned,
            StartDate = request.StartDate?.ToUniversalTime(),
            EndDate = request.EndDate?.ToUniversalTime()
        };

        _db.Sprints.Add(sprint);
        await _db.SaveChangesAsync(cancellationToken);

        var dto = MapSprintDto(sprint, Array.Empty<Issue>());
        await _notifier.NotifySprintUpdatedAsync(workspaceId, projectId, dto, cancellationToken);
        return dto;
    }

    public async Task<SprintDto> StartSprintAsync(Guid sprintId, CancellationToken cancellationToken = default)
    {
        var workspaceId = _tenant.WorkspaceId;
        var sprint = await _db.Sprints
            .Include(s => s.Issues)
            .FirstOrDefaultAsync(s => s.Id == sprintId && s.WorkspaceId == workspaceId, cancellationToken)
            ?? throw new NotFoundException($"Sprint '{sprintId}' not found.");

        if (sprint.Status != SprintStatus.Planned)
        {
            throw new ConflictException($"Only Planned sprints can be started. Current status: {sprint.Status}.");
        }

        var hasActive = await _db.Sprints
            .AnyAsync(s => s.ProjectId == sprint.ProjectId && s.Status == SprintStatus.Active && s.Id != sprintId, cancellationToken);
        if (hasActive)
        {
            throw new ConflictException("This project already has an Active sprint. Complete it before starting a new one.");
        }

        sprint.Status = SprintStatus.Active;
        sprint.StartDate ??= DateTime.UtcNow;
        sprint.EndDate ??= DateTime.UtcNow.AddDays(14);
        sprint.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.IncrementVersionAsync($"proj:{sprint.ProjectId}:ver", cancellationToken);

        var dto = MapSprintDto(sprint, sprint.Issues);
        await _notifier.NotifySprintUpdatedAsync(workspaceId, sprint.ProjectId, dto, cancellationToken);
        return dto;
    }

    public async Task<SprintDto> CompleteSprintAsync(Guid sprintId, CompleteSprintRequest? request, CancellationToken cancellationToken = default)
    {
        var workspaceId = _tenant.WorkspaceId;
        var sprint = await _db.Sprints
            .Include(s => s.Issues)
            .FirstOrDefaultAsync(s => s.Id == sprintId && s.WorkspaceId == workspaceId, cancellationToken)
            ?? throw new NotFoundException($"Sprint '{sprintId}' not found.");

        if (sprint.Status != SprintStatus.Active)
        {
            throw new ConflictException("Only an Active sprint can be completed.");
        }

        Guid? targetSprintId = request?.MoveUnfinishedToSprintId;
        if (targetSprintId.HasValue)
        {
            var validTarget = await _db.Sprints.AnyAsync(
                s => s.Id == targetSprintId.Value && s.ProjectId == sprint.ProjectId && s.Id != sprintId && s.Status != SprintStatus.Completed,
                cancellationToken);
            if (!validTarget)
            {
                throw new ValidationAppException("MoveUnfinishedToSprintId", "Target sprint must be an open sprint in the same project.");
            }
        }

        foreach (var issue in sprint.Issues.Where(i => i.Status != IssueStatus.Done))
        {
            issue.SprintId = targetSprintId;
            if (targetSprintId is null && issue.Status == IssueStatus.Todo)
            {
                issue.Status = IssueStatus.Backlog;
            }
            issue.UpdatedAt = DateTime.UtcNow;
        }

        sprint.Status = SprintStatus.Completed;
        sprint.EndDate = DateTime.UtcNow;
        sprint.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.IncrementVersionAsync($"proj:{sprint.ProjectId}:ver", cancellationToken);

        var dto = MapSprintDto(sprint, sprint.Issues);
        await _notifier.NotifySprintUpdatedAsync(workspaceId, sprint.ProjectId, dto, cancellationToken);
        return dto;
    }

    private static SprintDto MapSprintDto(Sprint s, ICollection<Issue> issues) =>
        new(
            s.Id,
            s.ProjectId,
            s.Name,
            s.Goal,
            s.Status.ToString(),
            s.StartDate,
            s.EndDate,
            issues.Count,
            issues.Count(i => i.Status == IssueStatus.Done),
            issues.Sum(i => i.StoryPoints ?? 0),
            issues.Where(i => i.Status == IssueStatus.Done).Sum(i => i.StoryPoints ?? 0));
}
