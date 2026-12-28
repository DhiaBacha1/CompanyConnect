using System.Net.Http.Headers;

namespace CompanyConnect.Web;

public record ProfileDto(
    Guid Id,
    string DisplayName,
    string Email,
    DateTime CreatedAt,
    string JobTitle,
    string Department,
    string Location,
    string Bio,
    long? AvatarVersion,
    int PostsCount,
    int GroupsCount,
    bool IsCurrentUser);

public record ProfileUpdate(
    string DisplayName,
    string JobTitle,
    string Department,
    string Location,
    string Bio);

public class ProfileApiClient(HttpClient http)
{
    public string AvatarUrl(Guid userId, long? version, string mediaToken)
        => new Uri(http.BaseAddress!,
            $"api/users/{userId}/avatar?t={mediaToken}" + (version is null ? "" : $"&v={version}")).ToString();

    public Task<ProfileDto?> GetAsync(Guid? userId = null, CancellationToken cancellationToken = default)
        => http.GetFromJsonOrDefaultAsync<ProfileDto>(
            userId is null ? "api/profile" : $"api/profile/{userId}", cancellationToken);

    public async Task<(ProfileDto? Profile, string? Error)> UpdateAsync(
        ProfileUpdate update, CancellationToken cancellationToken = default)
    {
        var response = await http.PutAsJsonAsync("api/profile", update, cancellationToken);
        return await ReadProfileAsync(response, "Could not update your profile.", cancellationToken);
    }

    public async Task<(ProfileDto? Profile, string? Error)> UploadAvatarAsync(
        byte[] data, string fileName, string contentType, CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(data);
        file.Headers.ContentType = new MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
        form.Add(file, "file", fileName);   // "file" must match the IFormFile parameter name in the API

        var response = await http.PutAsync("api/profile/avatar", form, cancellationToken);
        return await ReadProfileAsync(response, "Could not upload the photo.", cancellationToken);
    }

    public async Task<(ProfileDto? Profile, string? Error)> RemoveAvatarAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await http.DeleteAsync("api/profile/avatar", cancellationToken);
        return await ReadProfileAsync(response, "Could not remove the photo.", cancellationToken);
    }

    // Returns null on success, or an error message.
    public async Task<string?> ChangePasswordAsync(
        string currentPassword, string newPassword, CancellationToken cancellationToken = default)
    {
        var response = await http.PostAsJsonAsync(
            "api/profile/password", new { currentPassword, newPassword }, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonOrDefaultAsync<PostsApiClient.ErrorBody>(cancellationToken);
        return body?.Error ?? "Could not change your password.";
    }

    private static async Task<(ProfileDto? Profile, string? Error)> ReadProfileAsync(
        HttpResponseMessage response, string fallbackError, CancellationToken cancellationToken)
    {
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return (null, "Your session has expired. Please sign in again.");
        if (response.IsSuccessStatusCode)
            return (await response.Content.ReadFromJsonOrDefaultAsync<ProfileDto>(cancellationToken), null);

        var body = await response.Content.ReadFromJsonOrDefaultAsync<PostsApiClient.ErrorBody>(cancellationToken);
        return (null, body?.Error ?? fallbackError);
    }
}