using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Media;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace CompanyConnect.Api.Controllers;

public record PostExtrasRequest(List<Guid> Ids);
public record SetReactionRequest(string Type);

[ApiController]
[Authorize]
public class PostExtrasController(IPostExtrasService extras, MediaLinks links) : ControllerBase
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

    [HttpPost("api/post-documents/{documentId:guid}/link")]
    public Task<IActionResult> DocumentLink(Guid documentId, CancellationToken ct)
        => this.RunAsync(async () => Ok(new { token = await extras.GetDocumentTokenAsync(documentId, ct) }));

    // Always a download, never shown inside the site: a document is not trusted content.
    [AllowAnonymous]
    [HttpGet("api/post-documents/{documentId:guid}")]
    public async Task<IActionResult> Document(Guid documentId, [FromQuery] string? t, CancellationToken ct)
    {
        if (!links.IsValidForDocument(documentId, t) || await extras.GetDocumentAsync(documentId, ct) is not { } file)
            return NotFound();

        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Data, file.ContentType, file.FileName);
    }

    // Anonymous on purpose: an <img src="..."> tag cannot send the Bearer header.
    // The address is signed and temporary, and only given to people who can see the post.
    [AllowAnonymous]
    [HttpGet("api/post-images/{imageId:guid}")]
    public async Task<IActionResult> Image(Guid imageId, [FromQuery] string? t, CancellationToken ct)
    {
        if (!links.IsValidForPostImage(imageId, t))
            return NotFound();

        var image = await extras.GetImageAsync(imageId, ct);
        if (image is null)
            return NotFound();

        var createdAt = DateTime.SpecifyKind(image.CreatedAt, DateTimeKind.Utc);
        Response.Headers.CacheControl = "private, max-age=43200";   // a photo never changes
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(
            image.Data,
            image.ContentType,
            new DateTimeOffset(createdAt),
            new EntityTagHeaderValue($"\"{imageId:N}\""));
    }
}