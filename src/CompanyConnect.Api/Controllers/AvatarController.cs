using CompanyConnect.Application.Media;
using CompanyConnect.Application.Profiles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CompanyConnect.Api.Controllers;

// Anonymous on purpose: an <img> tag cannot send the Bearer header. The token given at sign-in replaces it.
[ApiController]
[AllowAnonymous]
[Route("api/users/{id:guid}/avatar")]
public class AvatarsController(IProfileReader profiles, MediaLinks links) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid id, [FromQuery] string? t, CancellationToken ct)
    {
        if (!links.IsValidForAvatars(t))
            return NotFound();

        var avatar = await profiles.GetAvatarAsync(id, ct);
        if (avatar is null)
            return NotFound();

        var updatedAt = DateTime.SpecifyKind(avatar.UpdatedAt, DateTimeKind.Utc);
        Response.Headers.CacheControl = "private, max-age=60";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(
            avatar.Data,
            avatar.ContentType,
            new DateTimeOffset(updatedAt),
            new EntityTagHeaderValue($"\"{updatedAt.Ticks}\""));
    }
}