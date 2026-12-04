using System.Net.Http.Json;
using System.Text.Json;

namespace CompanyConnect.Web;

internal static class HttpJsonExtensions
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static async Task<T?> ReadFromJsonOrDefaultAsync<T>(
        this HttpContent content,
        CancellationToken cancellationToken = default)
    {
        var json = await content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
            return default;

        try
        {
            return JsonSerializer.Deserialize<T>(json, Options);
        }
        catch (JsonException)
        {
            // Not JSON (for example the plain-text page of an unhandled server error):
            // callers then show their own friendly fallback message.
            return default;
        }
    }

    public static async Task<T?> GetFromJsonOrDefaultAsync<T>(
        this HttpClient http,
        string? requestUri,
        CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(requestUri, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new HttpRequestException("Authentication required.", null, response.StatusCode);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonOrDefaultAsync<T>(cancellationToken);
    }
}