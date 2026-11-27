using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SprintForge.Application.DTOs;
using SprintForge.Application.Services;

namespace SprintForge.API.Controllers;

[ApiController]
[Route("api/workspaces")]
[Authorize]
public class WorkspacesController : ControllerBase
{
    private readonly IWorkspaceService _workspaceService;

    public WorkspacesController(IWorkspaceService workspaceService)
    {
        _workspaceService = workspaceService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<WorkspaceDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyWorkspaces(CancellationToken cancellationToken)
    {
        var result = await _workspaceService.GetMyWorkspacesAsync(cancellationToken);
        return Ok(result);
    }

    [HttpPost]
    [ProducesResponseType(typeof(WorkspaceDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateWorkspace([FromBody] CreateWorkspaceRequest request, CancellationToken cancellationToken)
    {
        var created = await _workspaceService.CreateWorkspaceAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("{id:guid}/members")]
    [ProducesResponseType(typeof(IReadOnlyList<WorkspaceMemberDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMembers(Guid id, CancellationToken cancellationToken)
    {
        var members = await _workspaceService.GetMembersAsync(id, cancellationToken);
        return Ok(members);
    }

    [HttpGet("{id:guid}/invitations")]
    [Authorize(Roles = "Admin,ProjectManager")]
    [ProducesResponseType(typeof(IReadOnlyList<WorkspaceInvitationDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPendingInvitations(Guid id, CancellationToken cancellationToken)
    {
        var invitations = await _workspaceService.GetPendingInvitationsAsync(id, cancellationToken);
        return Ok(invitations);
    }

    [HttpGet("invitations/my")]
    [ProducesResponseType(typeof(IReadOnlyList<WorkspaceInvitationDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyInvitations(CancellationToken cancellationToken)
    {
        var invitations = await _workspaceService.GetMyInvitationsAsync(cancellationToken);
        return Ok(invitations);
    }

    [HttpPost("{id:guid}/invite")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(WorkspaceInvitationDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> InviteMember(Guid id, [FromBody] InviteMemberRequest request, CancellationToken cancellationToken)
    {
        var invitation = await _workspaceService.InviteMemberAsync(id, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, invitation);
    }

    [HttpPost("invitations/accept")]
    [ProducesResponseType(typeof(WorkspaceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> AcceptInvitation([FromBody] AcceptInvitationRequest request, CancellationToken cancellationToken)
    {
        var workspace = await _workspaceService.AcceptInvitationAsync(request.Token, cancellationToken);
        return Ok(workspace);
    }

    [HttpPatch("{id:guid}/members/{userId:guid}/role")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(WorkspaceMemberDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMemberRole(
        Guid id,
        Guid userId,
        [FromBody] UpdateMemberRoleRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _workspaceService.UpdateMemberRoleAsync(id, userId, request, cancellationToken);
        return Ok(updated);
    }
}
