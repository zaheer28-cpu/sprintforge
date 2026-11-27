using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SprintForge.Application.DTOs;
using SprintForge.Application.Services;

namespace SprintForge.API.Controllers;

[ApiController]
[Route("api/sprints")]
[Authorize]
public class SprintsController : ControllerBase
{
    private readonly ISprintService _sprintService;

    public SprintsController(ISprintService sprintService)
    {
        _sprintService = sprintService;
    }

    [HttpPatch("{id:guid}/start")]
    [Authorize(Roles = "Admin,ProjectManager")]
    [ProducesResponseType(typeof(SprintDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> StartSprint(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _sprintService.StartSprintAsync(id, cancellationToken));
    }

    [HttpPatch("{id:guid}/complete")]
    [Authorize(Roles = "Admin,ProjectManager")]
    [ProducesResponseType(typeof(SprintDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> CompleteSprint(Guid id, [FromBody] CompleteSprintRequest? request, CancellationToken cancellationToken)
    {
        return Ok(await _sprintService.CompleteSprintAsync(id, request, cancellationToken));
    }
}
