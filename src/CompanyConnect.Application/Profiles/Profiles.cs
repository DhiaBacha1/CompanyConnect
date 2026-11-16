namespace CompanyConnect.Application.Profiles;

public record ProfileDto(
    Guid Id,
    string DisplayName,
    string Email,
    DateTime CreatedAt,
    string JobTitle,
    string Department,
    string Location,
    string Bio,
    long? AvatarVersion,     // null = no photo; otherwise changes whenever the photo changes
    int PostsCount,
    int GroupsCount,
    bool IsCurrentUser);     // lets the UI decide: editable page or read-only page

// A null field means "leave unchanged".
public record UpdateProfileCommand(
    string DisplayName,
    string? JobTitle = null,
    string? Department = null,
    string? Location = null,
    string? Bio = null);

public record ChangePasswordCommand(string CurrentPassword, string NewPassword);

public record AvatarFile(byte[] Data, string ContentType, DateTime UpdatedAt);

public interface IProfileReader
{
    Task<ProfileDto?> GetCurrentAsync(CancellationToken ct = default);
    Task<ProfileDto?> GetByIdAsync(Guid userId, CancellationToken ct = default);
    Task<ProfileDto> UpdateCurrentAsync(UpdateProfileCommand command, CancellationToken ct = default);
    Task<AvatarFile?> GetAvatarAsync(Guid userId, CancellationToken ct = default);
    Task<ProfileDto> SetAvatarAsync(byte[] data, CancellationToken ct = default);
    Task<ProfileDto> RemoveAvatarAsync(CancellationToken ct = default);
    Task ChangePasswordAsync(ChangePasswordCommand command, CancellationToken ct = default);
}