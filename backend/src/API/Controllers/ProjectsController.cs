using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SprintForge.Application.Common.Models;
using SprintForge.Application.DTOs;
using SprintForge.Application.Services;

namespace SprintForge.API.Controllers;

[ApiController]
[Route("api/projects")]
[Authorize]
public class ProjectsController : ControllerBase
{
    private readonly IProjectService _projectService;
    private readonly ISprintService _sprintService;
    private readonly IIssueService _issueService;

    public ProjectsController(
        IProjectService projectService,
        ISprintService sprintService,
        IIssueService issueService)
    {
        _projectService = projectService;
        _sprintService = sprintService;
        _issueService = issueService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ProjectDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProjects(CancellationToken cancellationToken)
    {
        return Ok(await _projectService.GetProjectsAsync(cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ProjectDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProject(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _projectService.GetProjectByIdAsync(id, cancellationToken));
    }

    [HttpPost]
    [Authorize(Roles = "Admin,ProjectManager")]
    [ProducesResponseType(typeof(ProjectDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateProject([FromBody] CreateProjectRequest request, CancellationToken cancellationToken)
    {
        var created = await _projectService.CreateProjectAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetProject), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin,ProjectManager")]
    [ProducesResponseType(typeof(ProjectDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateProject(Guid id, [FromBody] UpdateProjectRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _projectService.UpdateProjectAsync(id, request, cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteProject(Guid id, CancellationToken cancellationToken)
    {
        await _projectService.DeleteProjectAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/sprints")]
    [ProducesResponseType(typeof(IReadOnlyList<SprintDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProjectSprints(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _sprintService.GetProjectSprintsAsync(id, cancellationToken));
    }

    [HttpPost("{id:guid}/sprints")]
    [Authorize(Roles = "Admin,ProjectManager")]
    [ProducesResponseType(typeof(SprintDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateSprint(Guid id, [FromBody] CreateSprintRequest request, CancellationToken cancellationToken)
    {
        var sprint = await _sprintService.CreateSprintAsync(id, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, sprint);
    }

    [HttpGet("{id:guid}/issues")]
    [ProducesResponseType(typeof(PagedResult<IssueDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProjectIssues(
        Guid id,
        [FromQuery] string? status,
        [FromQuery] Guid? assigneeId,
        [FromQuery] string? priority,
        [FromQuery] string? type,
        [FromQuery] Guid? sprintId,
        [FromQuery] bool? backlogOnly,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var filter = new IssueFilterQuery(status, assigneeId, priority, type, sprintId, backlogOnly, search, sortBy, sortDir, page, pageSize);
        var (result, cacheHit) = await _issueService.GetProjectIssuesAsync(id, filter, cancellationToken);
        Response.Headers["X-Cache"] = cacheHit ? "HIT" : "MISS";
        return Ok(result);
    }

    [HttpPost("{id:guid}/issues")]
    [Authorize(Roles = "Admin,ProjectManager,Developer")]
    [ProducesResponseType(typeof(IssueDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateIssue(Guid id, [FromBody] CreateIssueRequest request, CancellationToken cancellationToken)
    {
        var created = await _issueService.CreateIssueAsync(id, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}
