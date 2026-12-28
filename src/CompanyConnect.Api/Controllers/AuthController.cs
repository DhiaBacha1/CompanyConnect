using CompanyConnect.Application.Media;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Auth;
using CompanyConnect.Domain.Entities;
using CompanyConnect.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace CompanyConnect.Api.Controllers;

public record RegisterRequest(string Email, string Password, string DisplayName);
public record LoginRequest(string Email, string Password);
public record AuthResponse(string Token, DateTime ExpiresAt, Guid UserId, string DisplayName, bool IsAdmin, string MediaToken);

[ApiController]
[Route("api/auth")]
public class AuthController(
    UserManager<ApplicationUser> users,
    AppDbContext db,
    IConfiguration configuration,
    LoginThrottle throttle,
    MediaLinks links,
    ILogger<AuthController> logger) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct)
    {
        var email = request.Email?.Trim().ToLowerInvariant();
        var displayName = request.DisplayName?.Trim();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(displayName))
            return BadRequest(new { error = "Email and display name are required." });

        var identityUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = displayName
        };
        // The login account and the member profile are created together, or not at all.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await users.CreateAsync(identityUser, request.Password);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join(" ", result.Errors.Select(e => e.Description)) });

        db.DomainUsers.Add(new User
        {
            Id = identityUser.Id,
            Email = email,
            DisplayName = displayName
        });
        await db.SaveChangesAsync(ct);

        // Emails listed in the "Admin:Emails" setting become administrators when they register.
        if (AdminSeeder.GetAdminEmails(configuration).Contains(email))
            await users.AddToRoleAsync(identityUser, AppRoles.Admin);
        await transaction.CommitAsync(ct);

        await LogActivityAsync(identityUser.Id, ActivityType.Register, ct);
        return Ok(await CreateTokenAsync(identityUser));
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? "";
        if (throttle.IsBlocked(email))
            return StatusCode(StatusCodes.Status429TooManyRequests,
                new { error = "Too many failed attempts. Please try again in 15 minutes." });

        var identityUser = await users.FindByEmailAsync(email);
        if (identityUser is null || !await users.CheckPasswordAsync(identityUser, request.Password))
        {
            throttle.RecordFailure(email);
            return Unauthorized(new { error = "Invalid email or password." });
        }
        throttle.Reset(email);
        if (await users.IsLockedOutAsync(identityUser))
            return StatusCode(StatusCodes.Status403Forbidden,
                new { error = "This account has been deactivated. Please contact an administrator." });

        await LogActivityAsync(identityUser.Id, ActivityType.Login, ct);
        return Ok(await CreateTokenAsync(identityUser));
    }

    // Analytics must never be able to break a login.
    private async Task LogActivityAsync(Guid userId, ActivityType type, CancellationToken ct)
    {
        try
        {
            db.ActivityEvents.Add(new ActivityEvent { UserId = userId, Type = type });
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not record the {Type} activity event.", type);
        }
    }

    private async Task<AuthResponse> CreateTokenAsync(ApplicationUser user)
    {
        var expiresAt = DateTime.UtcNow.AddHours(8);
        var roles = await users.GetRolesAsync(user);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Email, user.Email ?? user.UserName ?? "")
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Key"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: configuration["Jwt:Issuer"],
            audience: configuration["Jwt:Audience"],
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        return new AuthResponse(
            new JwtSecurityTokenHandler().WriteToken(token),
            expiresAt,
            user.Id,
            user.DisplayName,
            roles.Contains(AppRoles.Admin),
            links.ForAvatars(user.Id, expiresAt));
    }
}