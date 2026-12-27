using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Moderation;
using CompanyConnect.Application.Posts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record SetAdminRequest(bool IsAdmin);
public record SetActiveRequest(bool IsActive);
public record ResolveReportRequest(string Action);

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin")]
public class AdminController(
    IAdminService admin,
    IModerationService moderation,
    IEngagementAnalyticsService analytics,
    ICurrentUser currentUser) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<AdminOverviewDto>> Overview(
        [FromQuery] int days = 30, CancellationToken ct = default)
        => Ok(await admin.GetOverviewAsync(days, ct));

    [HttpGet("engagement")]
    public async Task<ActionResult<AdminEngagementDto>> Engagement(
        [FromQuery] int days = 30, CancellationToken ct = default)
        => Ok(await analytics.GetAsync(days, ct));

    [HttpGet("users")]
    public async Task<ActionResult<PagedResult<AdminUserDto>>> Users(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
        => Ok(await admin.GetUsersAsync(search, page, pageSize, ct));

    [HttpPut("users/{id:guid}/admin")]
    public async Task<IActionResult> SetAdmin(Guid id, SetAdminRequest request, CancellationToken ct)
    {
        try
        {
            await admin.SetAdminAsync(id, request.IsAdmin, ct);
            return NoContent();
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

    [HttpPut("users/{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, SetActiveRequest request, CancellationToken ct)
    {
        try
        {
            await admin.SetActiveAsync(id, request.IsActive, currentUser.UserId, ct);
            return NoContent();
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

    [HttpGet("reports")]
    public async Task<ActionResult<PagedResult<ReportDto>>> Reports(
        [FromQuery] string status = "open", [FromQuery] int page = 1, [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
        => Ok(await moderation.GetReportsAsync(
            !string.Equals(status, "resolved", StringComparison.OrdinalIgnoreCase), page, pageSize, ct));

    [HttpGet("reports/open-count")]
    public async Task<ActionResult> OpenReportCount(CancellationToken ct)
        => Ok(new { count = await moderation.CountOpenReportsAsync(ct) });

    [HttpPost("reports/{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(Guid id, ResolveReportRequest request, CancellationToken ct)
    {
        if (!Enum.TryParse<ModerationAction>(request.Action, true, out var action))
            return BadRequest(new { error = "Unknown action." });

        try
        {
            await moderation.ResolveReportAsync(id, action, currentUser.UserId, ct);
            return NoContent();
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
}