namespace CompanyConnect.Web;

public record ProfileDto(Guid Id, string DisplayName, string Email, DateTime CreatedAt);

public class ProfileApiClient(HttpClient http)
{
    public Task<ProfileDto?> GetAsync(CancellationToken cancellationToken = default)
        => http.GetFromJsonOrDefaultAsync<ProfileDto>("api/profile", cancellationToken);
}
