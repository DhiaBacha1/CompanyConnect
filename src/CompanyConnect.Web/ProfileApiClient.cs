namespace CompanyConnect.Web;

public record ProfileDto(Guid Id, string DisplayName, string Email, DateTime CreatedAt);

public class ProfileApiClient(HttpClient http)
{
    public Task<ProfileDto?> GetAsync(CancellationToken cancellationToken = default)
        => http.GetFromJsonOrDefaultAsync<ProfileDto>("api/profile", cancellationToken);

    public async Task<(ProfileDto? Profile, string? Error)> UpdateAsync(
        string displayName, CancellationToken cancellationToken = default)
    {
        var response = await http.PutAsJsonAsync("api/profile", new { displayName }, cancellationToken);
        if (response.IsSuccessStatusCode)
            return (await response.Content.ReadFromJsonOrDefaultAsync<ProfileDto>(cancellationToken), null);

        var body = await response.Content.ReadFromJsonOrDefaultAsync<PostsApiClient.ErrorBody>(cancellationToken);
        return (null, body?.Error ?? "Could not update your profile.");
    }
}
