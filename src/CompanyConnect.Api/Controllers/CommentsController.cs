using CompanyConnect.Application.Posts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record CreateCommentRequest(string Content);

[ApiController]
[Authorize]
[Route("api/posts/{postId:guid}/comments")]
public class CommentsController(CreateCommentHandler create, GetCommentsHandler get) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<CommentDto>> Create(Guid postId, CreateCommentRequest req, CancellationToken ct)
    {
        try
        {
            var dto = await create.HandleAsync(new CreateCommentCommand(postId, req.Content), ct);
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
}
