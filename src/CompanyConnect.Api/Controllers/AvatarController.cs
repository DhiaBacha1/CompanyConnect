using CompanyConnect.Application.Profiles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CompanyConnect.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/users/{id:guid}/avatar")]
public class AvatarsController(IProfileReader profiles) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var avatar = await profiles.GetAvatarAsync(id, ct);
        if (avatar is null)
            return NotFound();

        var updatedAt = DateTime.SpecifyKind(avatar.UpdatedAt, DateTimeKind.Utc);
        Response.Headers.CacheControl = "public, max-age=60";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(
            avatar.Data,
            avatar.ContentType,
            new DateTimeOffset(updatedAt),
            new EntityTagHeaderValue($"\"{updatedAt.Ticks}\""));
    }
}