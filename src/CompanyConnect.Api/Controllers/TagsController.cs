using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Posts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/tags")]
public class TagsController(IMentionService mentions) : ControllerBase
{
    [HttpGet("trending")]
    public async Task<ActionResult<IReadOnlyList<TagCountDto>>> Trending(
        [FromQuery] int days = 7, [FromQuery] int take = 8, CancellationToken ct = default)
        => Ok(await mentions.GetTrendingTagsAsync(days, take, ct));

    [HttpGet("{tag}/posts")]
    public async Task<ActionResult<PagedResult<PostDto>>> Posts(
        string tag, [FromQuery] int page = 1, [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
        => Ok(await mentions.GetPostsByTagAsync(tag, page, pageSize, ct));
}