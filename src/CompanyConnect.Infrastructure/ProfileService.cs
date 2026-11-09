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
}
