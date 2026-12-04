using CompanyConnect.Application.Community;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CompanyConnect.Application.Groups;

namespace CompanyConnect.Api.Controllers;

// Extra group endpoints: pending invitations, cancelling them, removing members, leaving.
// (Inviting, joining and listing members stay in GroupsController.)
[ApiController]
[Authorize]
[Route("api/groups/{groupId:guid}")]
public class GroupMembersController(ICommunityService community) : ControllerBase
{
    [HttpGet("invitations")]
    public async Task<ActionResult<IReadOnlyList<PendingInvitationDto>>> PendingInvitations(
        Guid groupId, CancellationToken ct)
    {
        try
        {
            return Ok(await community.GetPendingInvitationsAsync(groupId, ct));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
    }

    [HttpDelete("invitations/{invitationId:guid}")]
    public Task<IActionResult> CancelInvitation(Guid groupId, Guid invitationId, CancellationToken ct)
        => RunAsync(() => community.CancelInvitationAsync(groupId, invitationId, ct));

    [HttpDelete("members/{userId:guid}")]
    public Task<IActionResult> RemoveMember(Guid groupId, Guid userId, CancellationToken ct)
        => RunAsync(() => community.RemoveMemberAsync(groupId, userId, ct));

    [HttpPost("leave")]
    public Task<IActionResult> Leave(Guid groupId, CancellationToken ct)
        => RunAsync(() => community.LeaveGroupAsync(groupId, ct));

    private async Task<IActionResult> RunAsync(Func<Task> action)
    {
        try
        {
            await action();
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
    }

    public record UpdateGroupRequest(string Name, string Description, bool IsPublic);

    [HttpPut]
    public async Task<ActionResult<GroupDto>> Update(
    Guid groupId, UpdateGroupRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await community.UpdateGroupAsync(
                groupId, request.Name, request.Description, request.IsPublic, ct));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
    }

    [HttpDelete]
    public Task<IActionResult> DeleteGroup(Guid groupId, CancellationToken ct)
        => RunAsync(() => community.DeleteGroupAsync(groupId, ct));

    [HttpPost("members/{userId:guid}/make-owner")]
    public Task<IActionResult> MakeOwner(Guid groupId, Guid userId, CancellationToken ct)
        => RunAsync(() => community.TransferOwnershipAsync(groupId, userId, ct));
}