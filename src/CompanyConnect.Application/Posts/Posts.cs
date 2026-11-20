using CompanyConnect.Domain.Entities;

namespace CompanyConnect.Application.Posts;

public record CreatePostCommand(string Content);
public record CreateGroupPostCommand(Guid GroupId, string Content);
public record PostDto(Guid Id, Guid AuthorId, string AuthorName, string Content, DateTime CreatedAt, Guid? GroupId = null, DateTime? EditedAt = null);
public interface ICurrentUser
{
    Guid UserId { get; }
    string DisplayName { get; }
}

public class CreateGroupPostHandler(IPostRepository posts, ICurrentUser currentUser)
{
    public async Task<PostDto> HandleAsync(CreateGroupPostCommand cmd, CancellationToken ct = default)
    {
        var content = cmd.Content?.Trim();
        if (cmd.GroupId == Guid.Empty)
            throw new ArgumentException("Group ID is required.");
        if (string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Post content cannot be empty.");
        if (content.Length > CreatePostHandler.MaxLength)
            throw new ArgumentException($"Post content cannot exceed {CreatePostHandler.MaxLength} characters.");
        if (!await posts.IsGroupMemberAsync(cmd.GroupId, currentUser.UserId, ct))
            throw new UnauthorizedAccessException("You must be a group member to publish.");

        var post = new Post
        {
            AuthorId = currentUser.UserId,
            GroupId = cmd.GroupId,
            Content = content
        };
        await posts.AddAsync(post, ct);
        return new PostDto(post.Id, post.AuthorId, currentUser.DisplayName,
            post.Content, post.CreatedAt, post.GroupId);
    }
}

public class GetGroupFeedHandler(IPostRepository posts, ICurrentUser currentUser)
{
    public async Task<IReadOnlyList<PostDto>> HandleAsync(Guid groupId, CancellationToken ct = default)
    {
        if (groupId == Guid.Empty)
            throw new ArgumentException("Group ID is required.");
        if (!await posts.CanAccessGroupAsync(groupId, currentUser.UserId, ct))
            throw new UnauthorizedAccessException("You cannot access this group.");
        return await posts.GetGroupFeedAsync(groupId, ct);
    }
}

public interface IPostRepository
{
    Task AddAsync(Post post, CancellationToken ct = default);
    Task<IReadOnlyList<PostDto>> GetFeedAsync(int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<PostDto>> GetGroupFeedAsync(Guid groupId, CancellationToken ct = default);
    Task<bool> IsGroupMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default);
    Task<bool> CanAccessGroupAsync(Guid groupId, Guid userId, CancellationToken ct = default);
}

public class CreatePostHandler(IPostRepository posts, ICurrentUser currentUser)
{
    public const int MaxLength = 2000;

    public async Task<PostDto> HandleAsync(CreatePostCommand cmd, CancellationToken ct = default)
    {
        var content = cmd.Content?.Trim();
        if (string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Post content cannot be empty.");
        if (content.Length > MaxLength)
            throw new ArgumentException($"Post content cannot exceed {MaxLength} characters.");

        var post = new Post { AuthorId = currentUser.UserId, Content = content };
        await posts.AddAsync(post, ct);

        return new PostDto(post.Id, post.AuthorId, currentUser.DisplayName, post.Content, post.CreatedAt);
    }
}

public class GetFeedHandler(IPostRepository posts)
{
    public Task<IReadOnlyList<PostDto>> HandleAsync(int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);
        return posts.GetFeedAsync(page, pageSize, ct);
    }
}