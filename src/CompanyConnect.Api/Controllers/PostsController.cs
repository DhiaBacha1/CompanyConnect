using CompanyConnect.Application.Posts;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record CreatePostRequest(string Content);

[ApiController]
[Route("api/posts")]
public class PostsController(CreatePostHandler create, GetFeedHandler feed) : ControllerBase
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
}