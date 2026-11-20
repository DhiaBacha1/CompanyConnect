using CompanyConnect.Application.Moderation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record CreateReportRequest(string TargetType, Guid TargetId, string Reason, string? Details);

[ApiController]
[Authorize]
[Route("api/reports")]
public class ReportsController(IModerationService moderation) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateReportRequest request, CancellationToken ct)
    {
        try
        {
            await moderation.ReportAsync(
                request.TargetType, request.TargetId, request.Reason, request.Details, ct);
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