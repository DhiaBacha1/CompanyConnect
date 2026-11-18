using CompanyConnect.Application.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record SetAdminRequest(bool IsAdmin);

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin")]
public class AdminController(IAdminService admin) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<AdminOverviewDto>> Overview(
        [FromQuery] int days = 30, CancellationToken ct = default)
        => Ok(await admin.GetOverviewAsync(days, ct));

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
}