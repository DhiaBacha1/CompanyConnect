using CompanyConnect.Application.Profiles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record UpdateProfileRequest(
    string DisplayName,
    string? JobTitle,
    string? Department,
    string? Location,
    string? Bio);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

[ApiController]
[Authorize]
[Route("api/profile")]
public class ProfileController(IProfileReader profiles) : ControllerBase
{
    private const long MaxUploadBytes = 3 * 1024 * 1024;
    private const long MaxAvatarBytes = 2 * 1024 * 1024;

    [HttpGet]
    public async Task<ActionResult<ProfileDto>> Get(CancellationToken ct)
    {
        var profile = await profiles.GetCurrentAsync(ct);
        return profile is null ? NotFound(new { error = "Profile not found." }) : Ok(profile);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProfileDto>> GetById(Guid id, CancellationToken ct)
    {
        var profile = await profiles.GetByIdAsync(id, ct);
        return profile is null ? NotFound(new { error = "Profile not found." }) : Ok(profile);
    }

    [HttpPut]
    public async Task<ActionResult<ProfileDto>> Update(
        UpdateProfileRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await profiles.UpdateCurrentAsync(
                new UpdateProfileCommand(
                    request.DisplayName, request.JobTitle, request.Department,
                    request.Location, request.Bio), ct));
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

    [HttpPut("avatar")]
    [RequestSizeLimit(MaxUploadBytes)]
    public async Task<ActionResult<ProfileDto>> UploadAvatar(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "No image was uploaded." });
        if (file.Length > MaxAvatarBytes)
            return BadRequest(new { error = "The image cannot exceed 2 MB." });

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);

        try
        {
            return Ok(await profiles.SetAvatarAsync(buffer.ToArray(), ct));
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

    [HttpDelete("avatar")]
    public async Task<ActionResult<ProfileDto>> RemoveAvatar(CancellationToken ct)
    {
        try
        {
            return Ok(await profiles.RemoveAvatarAsync(ct));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        try
        {
            await profiles.ChangePasswordAsync(
                new ChangePasswordCommand(request.CurrentPassword, request.NewPassword), ct);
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