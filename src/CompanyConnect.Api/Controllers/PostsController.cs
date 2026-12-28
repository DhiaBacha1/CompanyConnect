using CompanyConnect.Application.Posts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CompanyConnect.Application.Moderation;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Media;

namespace CompanyConnect.Api.Controllers;

public record CreatePostRequest(string Content);
public record EditContentRequest(string Content);

[ApiController]
[Authorize]
[Route("api/posts")]
public class PostsController(
    CreatePostHandler create,
    GetFeedHandler feed,
    CreateGroupPostHandler createGroupPost,
    GetGroupFeedHandler groupFeed,
    IModerationService moderation,
    IPostExtrasService extras,
    IMentionService mentions,
    IPostToolsService tools,
    ILogger<PostsController> logger) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<PostDto>> Create(CreatePostRequest req, CancellationToken ct)
    {
        try
        {
            var dto = await create.HandleAsync(new CreatePostCommand(req.Content), ct);
            return CreatedAtAction(nameof(GetFeed), null, dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet]
    public Task<IReadOnlyList<PostDto>> GetFeed(int page = 1, int pageSize = 20, CancellationToken ct = default)
        => feed.HandleAsync(page, pageSize, ct);

    [HttpPost("~/api/groups/{groupId:guid}/posts")]
    public async Task<ActionResult<PostDto>> CreateGroupPost(
        Guid groupId, CreatePostRequest req, CancellationToken ct)
    {
        try
        {
            var dto = await createGroupPost.HandleAsync(
                new CreateGroupPostCommand(groupId, req.Content), ct);
            return CreatedAtAction(nameof(GetGroupPosts), new { groupId }, dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
    }

    [HttpGet("~/api/groups/{groupId:guid}/posts")]
    public async Task<ActionResult<IReadOnlyList<PostDto>>> GetGroupPosts(
        Guid groupId, CancellationToken ct)
    {
        try
        {
            return Ok(await groupFeed.HandleAsync(groupId, ct));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PostDto>> Edit(Guid id, EditContentRequest req, CancellationToken ct)
    {
        try
        {
            return Ok(await moderation.EditPostAsync(id, req.Content, ct));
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

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        try
        {
            await moderation.DeletePostAsync(id, ct);
            return NoContent();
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
    // One request creates a post (in the feed, or in a group) together with its photos and documents.
    [HttpPost("compose")]
    [RequestSizeLimit(27_262_976)]   // 26 MB: 25 MB of photos and documents, plus the text
    public async Task<ActionResult<PostDto>> Compose(
        [FromForm] string? content,
        [FromForm] Guid? groupId,
        [FromForm(Name = "files")] List<IFormFile>? files,
        [FromForm(Name = "documents")] List<IFormFile>? attachments,
        [FromForm] List<string>? pollOptions,
        [FromForm] int? pollDays,
        CancellationToken ct)
    {
        try
        {
            var uploads = new List<UploadedImage>();
            foreach (var file in files ?? [])
                uploads.Add(new UploadedImage(await ReadAsync(file, ct), file.FileName));
            var documents = new List<UploadedDocument>();
            foreach (var file in attachments ?? [])
                documents.Add(new UploadedDocument(await ReadAsync(file, ct), file.FileName));

            // Check everything and store the files BEFORE creating the post.
            var poll = PollRules.Parse(pollOptions, pollDays);
            var media = await extras.StoreAsync(uploads, documents, ct);

            var dto = groupId is null
                ? await create.HandleAsync(new CreatePostCommand(content ?? ""), ct)
                : await createGroupPost.HandleAsync(new CreateGroupPostCommand(groupId.Value, content ?? ""), ct);

            await extras.AttachAsync(dto.Id, media, ct);
            if (poll is not null)
                await tools.AddPollAsync(dto.Id, poll, ct);
            try
            {
                await mentions.SyncPostAsync(dto.Id, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not index the mentions and hashtags of post {PostId}.", dto.Id);
            }
            return Ok(dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message });
        }
    }

    private static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }
}
