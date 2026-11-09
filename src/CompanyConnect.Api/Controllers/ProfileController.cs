using CompanyConnect.Application.Profiles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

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
}
