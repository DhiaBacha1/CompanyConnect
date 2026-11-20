using CompanyConnect.Application.Posts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CompanyConnect.Application.Moderation;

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
    IModerationService moderation) : ControllerBase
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
}