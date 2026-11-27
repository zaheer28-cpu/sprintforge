using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SprintForge.Application.DTOs;
using SprintForge.Application.Services;

namespace SprintForge.API.Controllers;

[ApiController]
[Route("api/issues")]
[Authorize]
public class IssuesController : ControllerBase
{
    private readonly IIssueService _issueService;

    public IssuesController(IIssueService issueService)
    {
        _issueService = issueService;
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(IssueDetailDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetIssue(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await _issueService.GetIssueByIdAsync(id, cancellationToken));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Admin,ProjectManager,Developer")]
    [ProducesResponseType(typeof(IssueDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateIssue(Guid id, [FromBody] UpdateIssueRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _issueService.UpdateIssueAsync(id, request, cancellationToken));
    }

    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = "Admin,ProjectManager,Developer")]
    [ProducesResponseType(typeof(IssueDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateIssueStatus(Guid id, [FromBody] UpdateIssueStatusRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _issueService.UpdateIssueStatusAsync(id, request, cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Admin,ProjectManager")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteIssue(Guid id, CancellationToken cancellationToken)
    {
        await _issueService.DeleteIssueAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/comments")]
    [Authorize(Roles = "Admin,ProjectManager,Developer")]
    [ProducesResponseType(typeof(IssueCommentDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddComment(Guid id, [FromBody] CreateCommentRequest request, CancellationToken cancellationToken)
    {
        var comment = await _issueService.AddCommentAsync(id, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, comment);
    }
}
