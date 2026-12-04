using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Insights;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

[ApiController]
[Authorize]
public class GroupInsightsController(IGroupInsightsService insights) : ControllerBase
{
    [HttpGet("api/groups/{groupId:guid}/insights")]
    public async Task<ActionResult<GroupInsightsDto>> GroupInsights(
        Guid groupId, [FromQuery] int days = 30, CancellationToken ct = default)
    {
        try
        {
            return Ok(await insights.GetGroupInsightsAsync(
                groupId, days, User.IsInRole(AppRoles.Admin), ct));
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

    [Authorize(Roles = AppRoles.Admin)]
    [HttpGet("api/admin/groups")]
    public async Task<ActionResult<AdminGroupsOverviewDto>> AdminGroups(
        [FromQuery] int days = 30, CancellationToken ct = default)
        => Ok(await insights.GetAdminOverviewAsync(days, ct));
}