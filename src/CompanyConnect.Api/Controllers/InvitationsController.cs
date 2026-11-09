using CompanyConnect.Application.Groups;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/invitations")]
public class InvitationsController(
    GetMyInvitationsHandler get,
    RespondToGroupInvitationHandler respond) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<GroupInvitationDto>> Get(CancellationToken ct = default)
        => get.HandleAsync(ct);

    [HttpPost("{invitationId:guid}/accept")]
    public Task<IActionResult> Accept(Guid invitationId, CancellationToken ct)
        => RespondAsync(invitationId, true, ct);

    [HttpPost("{invitationId:guid}/reject")]
    public Task<IActionResult> Reject(Guid invitationId, CancellationToken ct)
        => RespondAsync(invitationId, false, ct);

    private async Task<IActionResult> RespondAsync(
        Guid invitationId, bool accept, CancellationToken ct)
    {
        try
        {
            await respond.HandleAsync(invitationId, accept, ct);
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
    }
}