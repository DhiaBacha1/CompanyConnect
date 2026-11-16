using System.Net.Http.Json;
using System.Text.Json;

namespace CompanyConnect.Web;

internal static class HttpJsonExtensions
{
    public static async Task<T?> ReadFromJsonOrDefaultAsync<T>(
        this HttpContent content,
        CancellationToken cancellationToken = default)
    {
        var json = await content.ReadAsStringAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(json)
            ? default
            : JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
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
