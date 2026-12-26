using CompanyConnect.Domain.Entities;
using CompanyConnect.Application.Notifications;

namespace CompanyConnect.Application.Posts;

public record CreateCommentCommand(Guid PostId, string Content);
public record CommentDto(Guid Id, Guid PostId, Guid AuthorId, string AuthorName, string Content, DateTime CreatedAt, DateTime? EditedAt = null);
public interface ICommentRepository
{
    Task<bool> PostExistsAsync(Guid postId, CancellationToken ct = default);
    Task<Guid?> GetPostAuthorIdAsync(Guid postId, CancellationToken ct = default);
    Task<Guid?> GetPostGroupIdAsync(Guid postId, CancellationToken ct = default);
    Task AddAsync(Comment comment, CancellationToken ct = default);
    Task<IReadOnlyList<CommentDto>> GetByPostAsync(Guid postId, CancellationToken ct = default);
}

public class CreateCommentHandler(
    ICommentRepository comments,
    ICurrentUser currentUser,
    INotificationService notifications)
{
    public const int MaxLength = 2000;

    public async Task<CommentDto> HandleAsync(CreateCommentCommand cmd, CancellationToken ct = default)
    {
        var content = cmd.Content?.Trim();
        if (cmd.PostId == Guid.Empty)
            throw new ArgumentException("Post ID is required.");
        if (string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Comment content cannot be empty.");
        if (content.Length > MaxLength)
            throw new ArgumentException($"Comment content cannot exceed {MaxLength} characters.");
        if (!await comments.PostExistsAsync(cmd.PostId, ct))
            throw new KeyNotFoundException("Post not found.");

        var comment = new Comment
        {
            PostId = cmd.PostId,
            AuthorId = currentUser.UserId,
            Content = content
        };
        await comments.AddAsync(comment, ct);

        var postAuthorId = await comments.GetPostAuthorIdAsync(comment.PostId, ct);
        if (postAuthorId is not null && postAuthorId != currentUser.UserId)
        {
            await notifications.NotifyAsync(
                postAuthorId.Value,
                NotificationType.Comment,
                $"{currentUser.DisplayName} commented on your post.",
                PostLinks.For(comment.PostId, await comments.GetPostGroupIdAsync(comment.PostId, ct)),
                ct);
        }

        return new CommentDto(comment.Id, comment.PostId, comment.AuthorId,
            currentUser.DisplayName, comment.Content, comment.CreatedAt);
    }
}

public class GetCommentsHandler(ICommentRepository comments)
{
    public Task<IReadOnlyList<CommentDto>> HandleAsync(Guid postId, CancellationToken ct = default)
    {
        if (postId == Guid.Empty)
            throw new ArgumentException("Post ID is required.");
        return comments.GetByPostAsync(postId, ct);
    }
}
