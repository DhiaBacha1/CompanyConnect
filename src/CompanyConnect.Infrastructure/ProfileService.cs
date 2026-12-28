using CompanyConnect.Application.Media;
using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Profiles;
using CompanyConnect.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class ProfileReader(
    UserManager<ApplicationUser> users,
    AppDbContext db,
    ICurrentUser currentUser,
    IPhotoStore photos) : IProfileReader
{
    private const int MaxAvatarBytes = 2 * 1024 * 1024;

    public Task<ProfileDto?> GetCurrentAsync(CancellationToken ct = default)
        => GetByIdAsync(currentUser.UserId, ct);

    public async Task<ProfileDto?> GetByIdAsync(Guid userId, CancellationToken ct = default)
    {
        var identityUser = await users.FindByIdAsync(userId.ToString());
        if (identityUser is null)
            return null;

        var domainUser = await db.DomainUsers.AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == userId, ct);
        if (domainUser is null)
            return null;

        return await BuildAsync(identityUser, domainUser, ct);
    }

    public async Task<ProfileDto> UpdateCurrentAsync(
        UpdateProfileCommand command, CancellationToken ct = default)
    {
        var displayName = command.DisplayName?.Trim();
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Display name is required.");
        if (displayName.Length > 100)
            throw new ArgumentException("Display name cannot exceed 100 characters.");

        var jobTitle = Clean(command.JobTitle, 100, "Job title");
        var department = Clean(command.Department, 100, "Department");
        var location = Clean(command.Location, 100, "Location");
        var bio = Clean(command.Bio, 500, "Bio");

        var identityUser = await users.FindByIdAsync(currentUser.UserId.ToString());
        if (identityUser is null)
            throw new KeyNotFoundException("Profile not found.");

        var domainUser = await db.DomainUsers
            .FirstOrDefaultAsync(user => user.Id == identityUser.Id, ct);
        if (domainUser is null)
            throw new KeyNotFoundException("Profile not found.");

        identityUser.DisplayName = displayName;
        domainUser.DisplayName = displayName;
        if (jobTitle is not null) domainUser.JobTitle = jobTitle;
        if (department is not null) domainUser.Department = department;
        if (location is not null) domainUser.Location = location;
        if (bio is not null) domainUser.Bio = bio;

        await users.UpdateAsync(identityUser);
        await db.SaveChangesAsync(ct);

        return await BuildAsync(identityUser, domainUser, ct);
    }

    public async Task<AvatarFile?> GetAvatarAsync(Guid userId, CancellationToken ct = default)
    {
        var avatar = await db.UserAvatars.AsNoTracking()
            .FirstOrDefaultAsync(a => a.UserId == userId, ct);
        var data = avatar is null ? null : await photos.LoadAsync(avatar.Data, avatar.BlobName, ct);
        return data is null ? null : new AvatarFile(data, avatar!.ContentType, avatar.UpdatedAt);
    }

    public async Task<ProfileDto> SetAvatarAsync(byte[] data, CancellationToken ct = default)
    {
        if (data.Length == 0)
            throw new ArgumentException("The image is empty.");
        if (data.Length > MaxAvatarBytes)
            throw new ArgumentException("The image cannot exceed 2 MB.");

        // Never trust the client's Content-Type: check the file signature instead.
        var contentType = DetectImageType(data)
            ?? throw new ArgumentException("Only JPEG, PNG or WebP images are allowed.");

        var userId = currentUser.UserId;
        var exists = await db.DomainUsers.AnyAsync(user => user.Id == userId, ct);
        if (!exists)
            throw new KeyNotFoundException("Profile not found.");

        var stored = await photos.SaveAsync(data, contentType, ct);
        var avatar = await db.UserAvatars.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (avatar is null)
        {
            avatar = new UserAvatar { UserId = userId };
            db.UserAvatars.Add(avatar);
        }
        avatar.ContentType = contentType;
        avatar.Data = stored.Data;
        avatar.BlobName = stored.BlobName;
        avatar.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        return (await GetCurrentAsync(ct))!;
    }

    public async Task<ProfileDto> RemoveAvatarAsync(CancellationToken ct = default)
    {
        var userId = currentUser.UserId;
        var avatar = await db.UserAvatars.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (avatar is not null)
        {
            db.UserAvatars.Remove(avatar);
            await db.SaveChangesAsync(ct);
        }

        return (await GetCurrentAsync(ct))
            ?? throw new KeyNotFoundException("Profile not found.");
    }

    public async Task ChangePasswordAsync(ChangePasswordCommand command, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(command.CurrentPassword) || string.IsNullOrEmpty(command.NewPassword))
            throw new ArgumentException("Current and new passwords are required.");

        var identityUser = await users.FindByIdAsync(currentUser.UserId.ToString())
            ?? throw new KeyNotFoundException("Profile not found.");

        var result = await users.ChangePasswordAsync(
            identityUser, command.CurrentPassword, command.NewPassword);
        if (!result.Succeeded)
            throw new ArgumentException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }

    private async Task<ProfileDto> BuildAsync(
        ApplicationUser identityUser, User domainUser, CancellationToken ct)
    {
        var avatarUpdatedAt = await db.UserAvatars.AsNoTracking()
            .Where(a => a.UserId == domainUser.Id)
            .Select(a => (DateTime?)a.UpdatedAt)      // only the date, never the image bytes
            .FirstOrDefaultAsync(ct);
        var posts = await db.Posts.CountAsync(p => p.AuthorId == domainUser.Id, ct);
        var groups = await db.GroupMembers.CountAsync(m => m.UserId == domainUser.Id, ct);

        return new ProfileDto(
            domainUser.Id,
            identityUser.DisplayName,
            identityUser.Email ?? identityUser.UserName ?? "",
            domainUser.CreatedAt,
            domainUser.JobTitle,
            domainUser.Department,
            domainUser.Location,
            domainUser.Bio,
            avatarUpdatedAt?.Ticks,
            posts,
            groups,
            domainUser.Id == currentUser.UserId);
    }

    private static string? Clean(string? value, int max, string label)
    {
        if (value is null) return null;
        var trimmed = value.Trim();
        if (trimmed.Length > max)
            throw new ArgumentException($"{label} cannot exceed {max} characters.");
        return trimmed;
    }

    private static string? DetectImageType(byte[] d)
    {
        if (d.Length >= 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF)
            return "image/jpeg";
        if (d.Length >= 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47
            && d[4] == 0x0D && d[5] == 0x0A && d[6] == 0x1A && d[7] == 0x0A)
            return "image/png";
        if (d.Length >= 12 && d[0] == 0x52 && d[1] == 0x49 && d[2] == 0x46 && d[3] == 0x46
            && d[8] == 0x57 && d[9] == 0x45 && d[10] == 0x42 && d[11] == 0x50)
            return "image/webp";
        return null;
    }
}