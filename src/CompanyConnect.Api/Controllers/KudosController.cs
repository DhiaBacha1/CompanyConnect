using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Recognition;
using CompanyConnect.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record SendKudosRequest(Guid RecipientId, string Badge, string? Message);

[ApiController]
[Authorize]
[Route("api/kudos")]
public class KudosController(IKudosService kudos) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<KudosDto>>> Wall(
        [FromQuery] Guid? userId, [FromQuery] int page = 1, [FromQuery] int pageSize = 12, CancellationToken ct = default)
        => Ok(await kudos.GetWallAsync(userId, page, pageSize, ct));

    [HttpGet("summary/{userId:guid}")]
    public async Task<ActionResult<KudosSummaryDto>> Summary(Guid userId, CancellationToken ct)
        => Ok(await kudos.GetSummaryAsync(userId, ct));

    [HttpPost]
    public Task<IActionResult> Send(SendKudosRequest request, CancellationToken ct)
        => this.RunAsync(async () => Enum.TryParse<KudosBadge>(request.Badge, true, out var badge)
            ? Ok(await kudos.SendAsync(request.RecipientId, badge, request.Message, ct))
            : throw new ArgumentException("Choose a badge."));

    [HttpDelete("{id:guid}")]
    public Task<IActionResult> Delete(Guid id, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            await kudos.DeleteAsync(id, User.IsInRole(AppRoles.Admin), ct);
            return NoContent();
        });
}
