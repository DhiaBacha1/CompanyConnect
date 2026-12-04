using CompanyConnect.Application.Engagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CompanyConnect.Api.Controllers;

public record PostExtrasRequest(List<Guid> Ids);
public record SetReactionRequest(string Type);

[ApiController]
[Authorize]
public class PostExtrasController(IPostExtrasService extras) : ControllerBase
{
    [HttpPost("api/posts/extras")]
    public async Task<ActionResult<IReadOnlyList<PostExtrasDto>>> Extras(
        PostExtrasRequest request, CancellationToken ct)
        => Ok(await extras.GetExtrasAsync(request.Ids ?? [], ct));

    [HttpPut("api/posts/{postId:guid}/reaction")]
    public async Task<ActionResult<ReactionResultDto>> SetReaction(
        Guid postId, SetReactionRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await extras.SetReactionAsync(postId, request.Type, ct));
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

    // Anonymous on purpose: an <img src="..."> tag cannot send the Bearer header.
    // The id is a random GUID, and photos of hidden posts are not served.
    [AllowAnonymous]
    [HttpGet("api/post-images/{imageId:guid}")]
    public async Task<IActionResult> Image(Guid imageId, CancellationToken ct)
    {
        var image = await extras.GetImageAsync(imageId, ct);
        if (image is null)
            return NotFound();

        var createdAt = DateTime.SpecifyKind(image.CreatedAt, DateTimeKind.Utc);
        Response.Headers.CacheControl = "public, max-age=86400";   // a photo never changes
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(
            image.Data,
            image.ContentType,
            new DateTimeOffset(createdAt),
            new EntityTagHeaderValue($"\"{imageId:N}\""));
    }
}