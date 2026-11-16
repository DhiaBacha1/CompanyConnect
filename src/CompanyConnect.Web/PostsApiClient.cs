using System.Net.Http.Json;

namespace CompanyConnect.Web;

public record PostDto(Guid Id, Guid AuthorId, string AuthorName, string Content, DateTime CreatedAt, Guid? GroupId = null);
public record CommentDto(Guid Id, Guid PostId, Guid AuthorId, string AuthorName, string Content, DateTime CreatedAt);
public record ReactionSummaryDto(Guid PostId, string Type, int Count, bool CurrentUserReacted);

public class PostsApiClient(HttpClient http)
{
    public record ErrorBody(string? Error);

    public async Task<List<PostDto>> GetFeedAsync(int page = 1, int pageSize = 20)
        => await http.GetFromJsonOrDefaultAsync<List<PostDto>>($"api/posts?page={page}&pageSize={pageSize}") ?? [];

    // Returns null on success, or an error message.
    public async Task<string?> CreatePostAsync(string content)
    {
        var response = await http.PostAsJsonAsync("api/posts", new { content });
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
        return body?.Error ?? "Could not publish the post.";
    }

    public async Task<List<CommentDto>> GetCommentsAsync(Guid postId)
        => await http.GetFromJsonOrDefaultAsync<List<CommentDto>>($"api/posts/{postId}/comments") ?? [];

    public async Task<string?> CreateCommentAsync(Guid postId, string content)
    {
        var response = await http.PostAsJsonAsync($"api/posts/{postId}/comments", new { content });
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
        return body?.Error ?? "Could not publish the comment.";
    }

    public async Task<ReactionSummaryDto?> ToggleLikeAsync(Guid postId)
    {
        var response = await http.PostAsJsonAsync($"api/posts/{postId}/reactions", new { type = "Like" });
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new HttpRequestException("Authentication required.", null, response.StatusCode);
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonOrDefaultAsync<ReactionSummaryDto>();
    }
}