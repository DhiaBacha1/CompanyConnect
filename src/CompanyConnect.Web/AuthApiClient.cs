using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace CompanyConnect.Web;

public record AuthResponse(string Token, DateTime ExpiresAt, Guid UserId, string DisplayName);

public class AuthTokenStore(ProtectedSessionStorage storage)
{
    private const string StorageKey = "companyconnect.auth";
    private bool restored;

    public string? Token { get; private set; }
    public string? DisplayName { get; private set; }
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(Token);

    public async Task SetAsync(AuthResponse response)
    {
        Token = response.Token;
        DisplayName = response.DisplayName;
        await storage.SetAsync(StorageKey, response);
    }

    public async Task RestoreAsync()
    {
        if (restored) return;

        try
        {
            var result = await storage.GetAsync<AuthResponse>(StorageKey);
            if (result.Success && result.Value is not null && result.Value.ExpiresAt > DateTime.UtcNow)
            {
                Token = result.Value.Token;
                DisplayName = result.Value.DisplayName;
            }

            restored = true;
        }
        catch (InvalidOperationException)
        {
        }
    }

    public async Task ClearAsync()
    {
        Token = null;
        DisplayName = null;
        await storage.DeleteAsync(StorageKey);
    }
}

public class BearerTokenHandler(AuthTokenStore tokenStore) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await tokenStore.RestoreAsync();
        if (!string.IsNullOrWhiteSpace(tokenStore.Token))
            request.Headers.Authorization = new("Bearer", tokenStore.Token);
        return await base.SendAsync(request, cancellationToken);
    }
}

public class AuthApiClient(HttpClient http, AuthTokenStore tokenStore)
{
    private record ErrorBody(string? Error);

    public async Task<string?> LoginAsync(string email, string password)
    {
        var response = await http.PostAsJsonAsync("api/auth/login", new { email, password });
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
            return body?.Error ?? "Invalid email or password.";
        }

        var result = await response.Content.ReadFromJsonOrDefaultAsync<AuthResponse>();
        if (result is null) return "Invalid authentication response.";
        await tokenStore.SetAsync(result);
        return null;
    }

    public async Task<string?> RegisterAsync(string email, string password, string displayName)
    {
        var response = await http.PostAsJsonAsync(
            "api/auth/register", new { email, password, displayName });
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
            return body?.Error ?? "Could not create the account.";
        }

        var result = await response.Content.ReadFromJsonOrDefaultAsync<AuthResponse>();
        if (result is null) return "Invalid authentication response.";
        await tokenStore.SetAsync(result);
        return null;
    }

    public Task LogoutAsync() => tokenStore.ClearAsync();
}
