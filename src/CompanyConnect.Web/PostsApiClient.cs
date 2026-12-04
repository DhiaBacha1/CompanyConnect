using System.Net.Http.Json;
using System.Net.Http.Headers;

namespace CompanyConnect.Web;

public record PostDto(Guid Id, Guid AuthorId, string AuthorName, string Content, DateTime CreatedAt, Guid? GroupId = null, DateTime? EditedAt = null);
public record CommentDto(Guid Id, Guid PostId, Guid AuthorId, string AuthorName, string Content, DateTime CreatedAt, DateTime? EditedAt = null);
public record ReactionSummaryDto(Guid PostId, string Type, int Count, bool CurrentUserReacted);
public record ReactionCountDto(string Type, int Count);
public record PostExtrasDto(
    Guid PostId,
    List<ReactionCountDto> Reactions,
    string? MyReaction,
    List<Guid> ImageIds,
    List<MentionDto>? Mentions = null,
    List<CommentMentionDto>? CommentMentions = null); 
public record ReactionResultDto(Guid PostId, List<ReactionCountDto> Reactions, string? MyReaction);
public record ImageUpload(string FileName, string ContentType, byte[] Data);
public record MentionDto(Guid UserId, string Label);
public record CommentMentionDto(Guid CommentId, Guid UserId, string Label);
public record TagCountDto(string Tag, int Count);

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
    public Task<List<TagCountDto>?> GetTrendingTagsAsync(int days = 7, int take = 8)
    => http.GetFromJsonOrDefaultAsync<List<TagCountDto>>($"api/tags/trending?days={days}&take={take}");

    public Task<PagedResult<PostDto>?> GetPostsByTagAsync(string tag, int page, int pageSize)
        => http.GetFromJsonOrDefaultAsync<PagedResult<PostDto>>(
            $"api/tags/{Uri.EscapeDataString(tag)}/posts?page={page}&pageSize={pageSize}");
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

    // Used in <img src>: the API serves photos without a login (the id is a random GUID).
    public string ImageUrl(Guid imageId)
        => new Uri(http.BaseAddress!, $"api/post-images/{imageId}").ToString();

    // Reactions + photos of a whole page of posts, in one call.
    public async Task<Dictionary<Guid, PostExtrasDto>> GetExtrasAsync(IEnumerable<Guid> postIds)
    {
        var ids = postIds.ToList();
        if (ids.Count == 0)
            return [];

        var response = await http.PostAsJsonAsync("api/posts/extras", new { ids });
        response.EnsureSuccessStatusCode();
        var list = await response.Content.ReadFromJsonOrDefaultAsync<List<PostExtrasDto>>() ?? [];
        return list.ToDictionary(e => e.PostId);
    }

    public async Task<(ReactionResultDto? Result, string? Error)> SetReactionAsync(Guid postId, string type)
    {
        var response = await http.PutAsJsonAsync($"api/posts/{postId}/reaction", new { type });
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return (null, "Your session has expired. Please sign in again.");
        if (response.IsSuccessStatusCode)
            return (await response.Content.ReadFromJsonOrDefaultAsync<ReactionResultDto>(), null);

        var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
        return (null, body?.Error ?? "Could not update the reaction.");
    }

    // Creates a post (in the feed, or in a group when groupId is set) with its photos.
    // Returns null on success, or an error message.
    public async Task<string?> ComposeAsync(string content, Guid? groupId, IReadOnlyList<ImageUpload> images)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(content ?? ""), "content");
        if (groupId is not null)
            form.Add(new StringContent(groupId.Value.ToString()), "groupId");

        foreach (var image in images)
        {
            var part = new ByteArrayContent(image.Data);
            part.Headers.ContentType = new MediaTypeHeaderValue(
                string.IsNullOrWhiteSpace(image.ContentType) ? "application/octet-stream" : image.ContentType);
            form.Add(part, "files", image.FileName);
        }

        var response = await http.PostAsync("api/posts/compose", form);
        return await ReadErrorAsync(response, "Could not publish the post.");
    }
}