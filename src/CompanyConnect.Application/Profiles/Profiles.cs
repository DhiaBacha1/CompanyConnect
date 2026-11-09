namespace CompanyConnect.Application.Profiles;

public record ProfileDto(Guid Id, string DisplayName, string Email, DateTime CreatedAt);

public interface IProfileReader
{
    Task<ProfileDto?> GetCurrentAsync(CancellationToken ct = default);
}
