using CompanyConnect.Application.Posts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CompanyConnect.Application.Moderation;
using CompanyConnect.Application.Engagement;



namespace CompanyConnect.Api.Controllers;

public record CreateCommentRequest(string Content);

[ApiController]
[Authorize]
[Route("api/posts/{postId:guid}/comments")]
public class CommentsController(
    CreateCommentHandler create,
    GetCommentsHandler get,
    IModerationService moderation,
    IMentionService mentions,
    ILogger<CommentsController> logger) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<CommentDto>> Create(Guid postId, CreateCommentRequest req, CancellationToken ct)
    {
        try
        {
            var dto = await create.HandleAsync(new CreateCommentCommand(postId, req.Content), ct);
            try
            {
                await mentions.SyncCommentAsync(dto.Id, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not index the mentions of comment {CommentId}.", dto.Id);
            }
            return CreatedAtAction(nameof(Get), new { postId }, dto);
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

    [HttpGet]
    public Task<IReadOnlyList<CommentDto>> Get(Guid postId, CancellationToken ct = default)
        => get.HandleAsync(postId, ct);

    [HttpPut("{commentId:guid}")]
    public async Task<ActionResult<CommentDto>> Edit(
    Guid postId, Guid commentId, EditContentRequest req, CancellationToken ct)
    {
        try
        {
            return Ok(await moderation.EditCommentAsync(commentId, req.Content, ct));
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

    [HttpDelete("{commentId:guid}")]
    public async Task<IActionResult> Delete(Guid postId, Guid commentId, CancellationToken ct)
    {
        try
        {
            await moderation.DeleteCommentAsync(commentId, ct);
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
