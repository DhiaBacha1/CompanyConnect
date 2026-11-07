using System.Net.Http.Json;

namespace CompanyConnect.Web;

public record PostDto(Guid Id, Guid AuthorId, string AuthorName, string Content, DateTime CreatedAt);

public class PostsApiClient(HttpClient http)
{
    public record ErrorBody(string? Error);

    public async Task<List<PostDto>> GetFeedAsync(int page = 1, int pageSize = 20)
        => await http.GetFromJsonAsync<List<PostDto>>($"api/posts?page={page}&pageSize={pageSize}") ?? [];

    // Returns null on success, or an error message.
    public async Task<string?> CreatePostAsync(string content)
    {
        var response = await http.PostAsJsonAsync("api/posts", new { content });
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonAsync<ErrorBody>();
        return body?.Error ?? "Could not publish the post.";
    }
}