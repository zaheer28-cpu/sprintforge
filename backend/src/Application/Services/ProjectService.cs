using FluentValidation;
using Microsoft.EntityFrameworkCore;
using SprintForge.Application.Common.Exceptions;
using SprintForge.Application.Common.Interfaces;
using SprintForge.Application.DTOs;
using SprintForge.Domain.Entities;
using SprintForge.Domain.Enums;

namespace SprintForge.Application.Services;

public interface IProjectService
{
    Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(CancellationToken cancellationToken = default);
    Task<ProjectDto> GetProjectByIdAsync(Guid projectId, CancellationToken cancellationToken = default);
    Task<ProjectDto> CreateProjectAsync(CreateProjectRequest request, CancellationToken cancellationToken = default);
    Task<ProjectDto> UpdateProjectAsync(Guid projectId, UpdateProjectRequest request, CancellationToken cancellationToken = default);
    Task DeleteProjectAsync(Guid projectId, CancellationToken cancellationToken = default);
}

public class ProjectService : IProjectService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ICacheService _cache;
    private readonly IValidator<CreateProjectRequest> _createValidator;
    private readonly IValidator<UpdateProjectRequest> _updateValidator;

    public ProjectService(
        IAppDbContext db,
        ITenantContext tenant,
        ICacheService cache,
        IValidator<CreateProjectRequest> createValidator,
        IValidator<UpdateProjectRequest> updateValidator)
    {
        _db = db;
        _tenant = tenant;
        _cache = cache;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<IReadOnlyList<ProjectDto>> GetProjectsAsync(CancellationToken cancellationToken = default)
    {
        var workspaceId = _tenant.WorkspaceId;
        var cacheKey = $"ws:{workspaceId}:projects";

        var cached = await _cache.GetAsync<List<ProjectDto>>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var projects = await _db.Projects
            .Where(p => p.WorkspaceId == workspaceId && !p.IsArchived)
            .OrderBy(p => p.CreatedAt)
            .Select(p => new ProjectDto(
                p.Id,
                p.WorkspaceId,
                p.Name,
                p.Key,
                p.Description,
                p.GitHubRepository,
                p.NextIssueNumber,
                p.Issues.Count(i => i.Status != IssueStatus.Done),
                p.Issues.Count(i => i.Status == IssueStatus.Done),
                p.CreatedAt))
            .ToListAsync(cancellationToken);

        await _cache.SetAsync(cacheKey, projects, TimeSpan.FromMinutes(5), cancellationToken);
        return projects;
    }

    public async Task<ProjectDto> GetProjectByIdAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var workspaceId = _tenant.WorkspaceId;
        var project = await _db.Projects
            .Where(p => p.Id == projectId && p.WorkspaceId == workspaceId && !p.IsArchived)
            .Select(p => new ProjectDto(
                p.Id,
                p.WorkspaceId,
                p.Name,
                p.Key,
                p.Description,
                p.GitHubRepository,
                p.NextIssueNumber,
                p.Issues.Count(i => i.Status != IssueStatus.Done),
                p.Issues.Count(i => i.Status == IssueStatus.Done),
                p.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Project '{projectId}' was not found in the active workspace.");

        return project;
    }

    public async Task<ProjectDto> CreateProjectAsync(CreateProjectRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.ToDictionary());
        }

        var workspaceId = _tenant.WorkspaceId;
        var normalizedKey = request.Key.Trim().ToUpperInvariant();

        var keyExists = await _db.Projects
            .AnyAsync(p => p.WorkspaceId == workspaceId && p.Key == normalizedKey && !p.IsArchived, cancellationToken);

        if (keyExists)
        {
            throw new ConflictException($"Project key '{normalizedKey}' already exists in this workspace.");
        }

        var project = new Project
        {
            WorkspaceId = workspaceId,
            Name = request.Name.Trim(),
            Key = normalizedKey,
            Description = request.Description?.Trim(),
            GitHubRepository = request.GitHubRepository?.Trim(),
            NextIssueNumber = 1
        };

        _db.Projects.Add(project);
        await _db.SaveChangesAsync(cancellationToken);

        await _cache.RemoveAsync($"ws:{workspaceId}:projects", cancellationToken);

        return new ProjectDto(
            project.Id,
            project.WorkspaceId,
            project.Name,
            project.Key,
            project.Description,
            project.GitHubRepository,
            project.NextIssueNumber,
            0,
            0,
            project.CreatedAt);
    }

    public async Task<ProjectDto> UpdateProjectAsync(Guid projectId, UpdateProjectRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(validation.ToDictionary());
        }

        var workspaceId = _tenant.WorkspaceId;
        var project = await _db.Projects
            .FirstOrDefaultAsync(p => p.Id == projectId && p.WorkspaceId == workspaceId && !p.IsArchived, cancellationToken)
            ?? throw new NotFoundException($"Project '{projectId}' not found.");

        project.Name = request.Name.Trim();
        project.Description = request.Description?.Trim();
        project.GitHubRepository = request.GitHubRepository?.Trim();
        project.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        await _cache.RemoveAsync($"ws:{workspaceId}:projects", cancellationToken);

        return await GetProjectByIdAsync(projectId, cancellationToken);
    }

    public async Task DeleteProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var workspaceId = _tenant.WorkspaceId;
        var project = await _db.Projects
            .FirstOrDefaultAsync(p => p.Id == projectId && p.WorkspaceId == workspaceId && !p.IsArchived, cancellationToken)
            ?? throw new NotFoundException($"Project '{projectId}' not found.");

        project.IsArchived = true;
        project.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        await _cache.RemoveAsync($"ws:{workspaceId}:projects", cancellationToken);
    }
}
