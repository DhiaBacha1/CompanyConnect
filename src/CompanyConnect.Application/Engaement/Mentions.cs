using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Posts;

namespace CompanyConnect.Application.Engagement;

public record MentionDto(Guid UserId, string Label);
public record CommentMentionDto(Guid CommentId, Guid UserId, string Label);
public record TagCountDto(string Tag, int Count);

public interface IMentionService
{
    // Re-reads the stored text of a post / comment: rebuilds its hashtags and mentions,
    // and notifies the people who are newly mentioned.
    Task SyncPostAsync(Guid postId, CancellationToken ct = default);
    Task SyncCommentAsync(Guid commentId, CancellationToken ct = default);

    Task<IReadOnlyList<TagCountDto>> GetTrendingTagsAsync(int days, int take, CancellationToken ct = default);
    Task<PagedResult<PostDto>> GetPostsByTagAsync(string tag, int page, int pageSize, CancellationToken ct = default);
}