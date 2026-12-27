using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace CompanyConnect.Web;

public record AuthResponse(string Token, DateTime ExpiresAt, Guid UserId, string DisplayName, bool IsAdmin = false, string? MediaToken = null);
public class AuthTokenStore(ProtectedSessionStorage storage)
{
    private const string StorageKey = "companyconnect.auth";
    private bool restored;
    private bool persistentClearPending;

    public string? Token { get; private set; }
    public string? DisplayName { get; private set; }
    public bool IsAdmin { get; private set; }
    public Guid? UserId { get; private set; }
    public string? MediaToken { get; private set; }   // opens the profile pictures
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(Token);
    public bool IsReady { get; private set; }
    public bool PersistentClearPending => persistentClearPending;

    public async Task SetAsync(AuthResponse response)
    {
        Token = response.Token;
        DisplayName = response.DisplayName;
        UserId = response.UserId;
        IsAdmin = response.IsAdmin;
        MediaToken = response.MediaToken;
        persistentClearPending = false;
        restored = true;
        IsReady = true;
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
                UserId = result.Value.UserId;
                IsAdmin = result.Value.IsAdmin;
                MediaToken = result.Value.MediaToken;
            }
            else if (result.Success && result.Value is not null)
            {
                persistentClearPending = true;
            }

            restored = true;
            IsReady = true;
        }
        catch (InvalidOperationException)
        {
            restored = true;
            IsReady = true;
        }
    }

    public async Task ClearAsync()
    {
        Token = null;
        DisplayName = null;
        UserId = null;
        IsAdmin = false;
        MediaToken = null;
        persistentClearPending = true;
        await ClearPersistentAsync();
    }

    public void InvalidateInMemory()
    {
        Token = null;
        DisplayName = null;
        UserId = null;
        IsAdmin = false;
        MediaToken = null;
        persistentClearPending = true;
        IsReady = true;
    }

    public async Task ClearPersistentAsync()
    {
        if (!persistentClearPending) return;

        try
        {
            await storage.DeleteAsync(StorageKey);
            persistentClearPending = false;
        }
        catch (InvalidOperationException)
        {
        }
    }
}

public class BearerTokenHandler(CircuitServicesAccessor circuit) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // IHttpClientFactory builds handlers in their own DI scope, so injecting AuthTokenStore here
        // would give an EMPTY store. Resolve the store that belongs to the current Blazor circuit.
        var tokenStore = circuit.Services?.GetService<AuthTokenStore>();
        if (tokenStore is not null)
        {
            await tokenStore.RestoreAsync();
            if (!string.IsNullOrWhiteSpace(tokenStore.Token))
                request.Headers.Authorization = new("Bearer", tokenStore.Token);
        }
        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            tokenStore?.InvalidateInMemory();
        return response;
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