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
    List<PostImageLink> Images,
    List<MentionDto>? Mentions = null,
    List<CommentMentionDto>? CommentMentions = null,
    PollDto? Poll = null,
    bool Saved = false,
    List<PostDocumentDto>? Documents = null); 
public record ReactionResultDto(Guid PostId, List<ReactionCountDto> Reactions, string? MyReaction);
public record PostImageLink(Guid Id, string Token);
public record PostDocumentDto(Guid Id, string FileName, long Size);
public record ImageUpload(string FileName, string ContentType, byte[] Data);
public record MentionDto(Guid UserId, string Label);
public record CommentMentionDto(Guid CommentId, Guid UserId, string Label);
public record PollOptionDto(Guid Id, string Text, int? Votes);
public record PollDto(List<PollOptionDto> Options, int TotalVotes, Guid? MyVote, DateTime ClosesAt, bool IsClosed);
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

    // Used in <img src>: the token replaces the login, for this photo and a few hours.
    public string ImageUrl(PostImageLink image)
        => new Uri(http.BaseAddress!, $"api/post-images/{image.Id}?t={image.Token}").ToString();

    private record DocumentLink(string Token);

    // Null when the user can no longer see the post.
    public async Task<string?> GetDocumentAddressAsync(Guid documentId)
    {
        var response = await http.PostAsync($"api/post-documents/{documentId}/link", null);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        var link = await response.Content.ReadFromJsonOrDefaultAsync<DocumentLink>();
        return link is null ? null : new Uri(http.BaseAddress!, $"api/post-documents/{documentId}?t={link.Token}").ToString();
    }

    // Reactions + photos of a whole page of posts, in one call.
    public async Task<Dictionary<Guid, PostExtrasDto>> GetExtrasAsync(IEnumerable<Guid> postIds)
    {
        var result = new Dictionary<Guid, PostExtrasDto>();
        foreach (var ids in postIds.Distinct().Chunk(100))   // the API answers for 100 posts at a time
            foreach (var item in await PostListAsync<PostExtrasDto>("api/posts/extras", ids))
                result[item.PostId] = item;
        return result;
    }

    // The comments of a whole page of posts, in one call.
    public async Task<Dictionary<Guid, List<CommentDto>>> GetCommentsAsync(IEnumerable<Guid> postIds)
    {
        var all = new List<CommentDto>();
        foreach (var ids in postIds.Distinct().Chunk(100))
            all.AddRange(await PostListAsync<CommentDto>("api/posts/comments", ids));
        return all.GroupBy(c => c.PostId).ToDictionary(g => g.Key, g => g.ToList());
    }

    private async Task<List<T>> PostListAsync<T>(string url, Guid[] ids)
    {
        var response = await http.PostAsJsonAsync(url, new { ids });
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException("The request failed.", null, response.StatusCode);
        return await response.Content.ReadFromJsonOrDefaultAsync<List<T>>() ?? [];
    }

    // Null when the post was deleted or is not visible.
    public async Task<PostDto?> GetPostAsync(Guid postId)
    {
        try
        {
            return await http.GetFromJsonOrDefaultAsync<PostDto>($"api/posts/{postId}");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<(PollDto? Poll, string? Error)> VoteAsync(Guid postId, Guid optionId)
    {
        var response = await http.PutAsJsonAsync($"api/posts/{postId}/vote", new { optionId });
        var error = await ReadErrorAsync(response, "Could not save your vote.");
        return error is null
            ? (await response.Content.ReadFromJsonOrDefaultAsync<PollDto>(), null)
            : (null, error);
    }

    public async Task<string?> SetSavedAsync(Guid postId, bool saved)
        => await ReadErrorAsync(
            saved ? await http.PutAsync($"api/posts/{postId}/saved", null) : await http.DeleteAsync($"api/posts/{postId}/saved"),
            "Could not save the post.");

    public Task<PagedResult<PostDto>?> GetSavedAsync(int page, int pageSize)
        => http.GetFromJsonOrDefaultAsync<PagedResult<PostDto>>($"api/posts/saved?page={page}&pageSize={pageSize}");

    public async Task<List<PostDto>> GetPinnedAsync()
        => await http.GetFromJsonOrDefaultAsync<List<PostDto>>("api/posts/pinned") ?? [];

    public async Task<string?> SetPinnedAsync(Guid postId, bool pinned)
        => await ReadErrorAsync(
            await http.PutAsJsonAsync($"api/posts/{postId}/pin", new { pinned }), "Could not change the announcement.");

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

    // Creates a post (in the feed, or in a group when groupId is set) with its photos and documents.
    // Returns null on success, or an error message.
    public async Task<string?> ComposeAsync(string content, Guid? groupId, IReadOnlyList<ImageUpload> images,
        IReadOnlyList<string>? pollOptions = null, int pollDays = 7, IReadOnlyList<ImageUpload>? documents = null)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(content ?? ""), "content");
        if (groupId is not null)
            form.Add(new StringContent(groupId.Value.ToString()), "groupId");

        if (pollOptions is { Count: > 0 })
        {
            foreach (var option in pollOptions)
                form.Add(new StringContent(option), "pollOptions");
            form.Add(new StringContent(pollDays.ToString(System.Globalization.CultureInfo.InvariantCulture)), "pollDays");
        }

        foreach (var image in images)
            AddFile("files", image);
        foreach (var document in documents ?? [])
            AddFile("documents", document);

        void AddFile(string field, ImageUpload file)
        {
            // The API looks at the content itself to know the type.
            var part = new ByteArrayContent(file.Data);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(part, field, file.FileName);
        }

        var response = await http.PostAsync("api/posts/compose", form);
        return await ReadErrorAsync(response, "Could not publish the post.");
    }
}