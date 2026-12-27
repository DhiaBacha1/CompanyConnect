using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Home;
using CompanyConnect.Application.Posts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record PostIdsRequest(List<Guid> Ids);
public record VoteRequest(Guid OptionId);
public record SetPinnedRequest(bool Pinned);

[ApiController]
[Authorize]
[Route("api/posts")]
public class PostToolsController(IPostToolsService posts, IHomeService home) : ControllerBase
{
    [HttpGet("~/api/home")]
    public async Task<ActionResult<HomeDto>> Home(CancellationToken ct) => Ok(await home.GetAsync(ct));

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Get(Guid id, CancellationToken ct)
        => this.RunAsync(async () => Ok(await posts.GetPostAsync(id, ct)));

    [HttpPost("comments")]
    public async Task<ActionResult<IReadOnlyList<CommentDto>>> Comments(PostIdsRequest request, CancellationToken ct)
        => Ok(await posts.GetCommentsAsync(request.Ids ?? [], ct));

    [HttpPut("{id:guid}/vote")]
    public Task<IActionResult> Vote(Guid id, VoteRequest request, CancellationToken ct)
        => this.RunAsync(async () => Ok(await posts.VoteAsync(id, request.OptionId, ct)));

    [HttpGet("saved")]
    public async Task<ActionResult<PagedResult<PostDto>>> Saved(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
        => Ok(await posts.GetSavedAsync(page, pageSize, ct));

    [HttpPut("{id:guid}/saved")]
    public Task<IActionResult> Save(Guid id, CancellationToken ct) => SetSavedAsync(id, true, ct);

    [HttpDelete("{id:guid}/saved")]
    public Task<IActionResult> Unsave(Guid id, CancellationToken ct) => SetSavedAsync(id, false, ct);

    [HttpGet("pinned")]
    public async Task<ActionResult<IReadOnlyList<PostDto>>> Pinned(CancellationToken ct)
        => Ok(await posts.GetPinnedAsync(ct));

    [Authorize(Roles = AppRoles.Admin)]
    [HttpPut("{id:guid}/pin")]
    public Task<IActionResult> Pin(Guid id, SetPinnedRequest request, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            await posts.SetPinnedAsync(id, request.Pinned, ct);
            return NoContent();
        });

    private Task<IActionResult> SetSavedAsync(Guid id, bool saved, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            await posts.SetSavedAsync(id, saved, ct);
            return NoContent();
        });
}
