using CompanyConnect.Application.Profiles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record UpdateProfileRequest(string DisplayName);

[ApiController]
[Authorize]
[Route("api/profile")]
public class ProfileController(IProfileReader profiles) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<ProfileDto>> Get(CancellationToken ct)
    {
        var profile = await profiles.GetCurrentAsync(ct);
        return profile is null ? NotFound(new { error = "Profile not found." }) : Ok(profile);
    }

    [HttpPut]
    public async Task<ActionResult<ProfileDto>> Update(
        UpdateProfileRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await profiles.UpdateCurrentAsync(
                new UpdateProfileCommand(request.DisplayName), ct));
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
