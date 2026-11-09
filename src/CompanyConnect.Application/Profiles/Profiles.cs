namespace CompanyConnect.Application.Profiles;

public record ProfileDto(Guid Id, string DisplayName, string Email, DateTime CreatedAt);
public record UpdateProfileCommand(string DisplayName);

public interface IProfileReader
{
    Task<ProfileDto?> GetCurrentAsync(CancellationToken ct = default);
    Task<ProfileDto> UpdateCurrentAsync(UpdateProfileCommand command, CancellationToken ct = default);
}
