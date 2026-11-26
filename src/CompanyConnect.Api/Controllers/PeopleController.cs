using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Community;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/people")]
public class PeopleController(ICommunityService community) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<PersonDto>>> Search(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 12,
        CancellationToken ct = default)
        => Ok(await community.SearchPeopleAsync(search, page, pageSize, ct));
}