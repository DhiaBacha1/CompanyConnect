using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Profiles;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class ProfileReader(
    UserManager<ApplicationUser> users,
    AppDbContext db,
    ICurrentUser currentUser) : IProfileReader
{
    public async Task<ProfileDto?> GetCurrentAsync(CancellationToken ct = default)
    {
        var identityUser = await users.FindByIdAsync(currentUser.UserId.ToString());
        if (identityUser is null)
            return null;

        var domainUser = await db.DomainUsers
            .Where(user => user.Id == identityUser.Id)
            .Select(user => new { user.CreatedAt })
            .FirstOrDefaultAsync(ct);

        if (domainUser is null)
            return null;

        return new ProfileDto(
            identityUser.Id,
            identityUser.DisplayName,
            identityUser.Email ?? identityUser.UserName ?? "",
            domainUser.CreatedAt);
    }

    public async Task<ProfileDto> UpdateCurrentAsync(
        UpdateProfileCommand command, CancellationToken ct = default)
    {
        var displayName = command.DisplayName?.Trim();
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Display name is required.");
        if (displayName.Length > 100)
            throw new ArgumentException("Display name cannot exceed 100 characters.");

        var identityUser = await users.FindByIdAsync(currentUser.UserId.ToString());
        if (identityUser is null)
            throw new KeyNotFoundException("Profile not found.");

        var domainUser = await db.DomainUsers
            .FirstOrDefaultAsync(user => user.Id == identityUser.Id, ct);
        if (domainUser is null)
            throw new KeyNotFoundException("Profile not found.");

        identityUser.DisplayName = displayName;
        domainUser.DisplayName = displayName;
        await users.UpdateAsync(identityUser);
        await db.SaveChangesAsync(ct);

        return new ProfileDto(identityUser.Id, displayName,
            identityUser.Email ?? identityUser.UserName ?? "", domainUser.CreatedAt);
    }
}
