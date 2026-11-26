using System.Net.Http.Json;

namespace CompanyConnect.Web;

public record PostDto(Guid Id, Guid AuthorId, string AuthorName, string Content, DateTime CreatedAt, Guid? GroupId = null, DateTime? EditedAt = null);
public record CommentDto(Guid Id, Guid PostId, Guid AuthorId, string AuthorName, string Content, DateTime CreatedAt, DateTime? EditedAt = null);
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
    public async Task<string?> EditPostAsync(Guid postId, string content)
    {
        var response = await http.PutAsJsonAsync($"api/posts/{postId}", new { content });
        return await ReadErrorAsync(response, "Could not update the post.");
    }

    public async Task<string?> DeletePostAsync(Guid postId)
    {
        var response = await http.DeleteAsync($"api/posts/{postId}");
        return await ReadErrorAsync(response, "Could not delete the post.");
    }

    public async Task<string?> EditCommentAsync(Guid postId, Guid commentId, string content)
    {
        var response = await http.PutAsJsonAsync($"api/posts/{postId}/comments/{commentId}", new { content });
        return await ReadErrorAsync(response, "Could not update the comment.");
    }

    public async Task<string?> DeleteCommentAsync(Guid postId, Guid commentId)
    {
        var response = await http.DeleteAsync($"api/posts/{postId}/comments/{commentId}");
        return await ReadErrorAsync(response, "Could not delete the comment.");
    }

    public async Task<string?> ReportAsync(string targetType, Guid targetId, string reason, string? details)
    {
        var response = await http.PostAsJsonAsync("api/reports", new { targetType, targetId, reason, details });
        return await ReadErrorAsync(response, "Could not send the report.");
    }

    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response, string fallback)
    {
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
        return body?.Error ?? fallback;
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