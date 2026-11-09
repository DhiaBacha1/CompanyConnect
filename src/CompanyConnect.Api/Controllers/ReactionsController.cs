using CompanyConnect.Application.Posts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record ToggleReactionRequest(string Type = "Like");

[ApiController]
[Authorize]
[Route("api/posts/{postId:guid}/reactions")]
public class ReactionsController(ToggleReactionHandler toggle) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ReactionSummaryDto>> Toggle(
        Guid postId, ToggleReactionRequest? req, CancellationToken ct)
    {
        try
        {
            var dto = await toggle.HandleAsync(
                new ToggleReactionCommand(postId, req?.Type ?? "Like"), ct);
            return Ok(dto);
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
