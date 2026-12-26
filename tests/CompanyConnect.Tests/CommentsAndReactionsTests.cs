using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Domain.Entities;

namespace CompanyConnect.Tests;

public class CommentsAndReactionsTests
{
    private static readonly Guid PostId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly FakeUser User = new(UserId, "Test User");

    [Fact]
    public async Task CreateComment_TrimsContentAndUsesCurrentUser()
    {
        var repository = new FakeCommentRepository { PostExists = true };
        var result = await new CreateCommentHandler(repository, User, new FakeNotificationService())
            .HandleAsync(new CreateCommentCommand(PostId, "  Hello  "));

        Assert.Equal("Hello", result.Content);
        Assert.Equal(UserId, result.AuthorId);
        Assert.Single(repository.Comments);
    }

    [Fact]
    public async Task CreateComment_RejectsEmptyContent()
    {
        var repository = new FakeCommentRepository { PostExists = true };

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new CreateCommentHandler(repository, User, new FakeNotificationService())
                .HandleAsync(new CreateCommentCommand(PostId, "  ")));
    }

    [Fact]
    public async Task CreateComment_RejectsMissingPost()
    {
        var repository = new FakeCommentRepository { PostExists = false };

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            new CreateCommentHandler(repository, User, new FakeNotificationService())
                .HandleAsync(new CreateCommentCommand(PostId, "Hello")));
    }

    [Fact]
    public async Task ToggleReaction_TogglesCurrentUsersLike()
    {
        var repository = new FakeReactionRepository();
        var handler = new ToggleReactionHandler(repository, User, new FakeNotificationService());

        var added = await handler.HandleAsync(new ToggleReactionCommand(PostId));
        var removed = await handler.HandleAsync(new ToggleReactionCommand(PostId));

        Assert.True(added.CurrentUserReacted);
        Assert.Equal(1, added.Count);
        Assert.False(removed.CurrentUserReacted);
        Assert.Equal(0, removed.Count);
    }

    private sealed class FakeUser(Guid userId, string displayName) : ICurrentUser
    {
        public Guid UserId { get; } = userId;
        public string DisplayName { get; } = displayName;
    }

    private sealed class FakeCommentRepository : ICommentRepository
    {
        public bool PostExists { get; init; }
        public List<Comment> Comments { get; } = [];

        public Task<bool> PostExistsAsync(Guid postId, CancellationToken ct = default)
            => Task.FromResult(PostExists);

        public Task<Guid?> GetPostAuthorIdAsync(Guid postId, CancellationToken ct = default)
            => Task.FromResult<Guid?>(null);

        public Task<Guid?> GetPostGroupIdAsync(Guid postId, CancellationToken ct = default)
            => Task.FromResult<Guid?>(null);

        public Task AddAsync(Comment comment, CancellationToken ct = default)
        {
            Comments.Add(comment);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<CommentDto>> GetByPostAsync(Guid postId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<CommentDto>>([]);
    }

    private sealed class FakeReactionRepository : IReactionRepository
    {
        private readonly HashSet<(Guid PostId, Guid UserId, string Type)> reactions = [];

        public Task<Guid?> GetPostAuthorIdAsync(Guid postId, CancellationToken ct = default)
            => Task.FromResult<Guid?>(null);

        public Task<Guid?> GetPostGroupIdAsync(Guid postId, CancellationToken ct = default)
            => Task.FromResult<Guid?>(null);

        public Task<ReactionSummaryDto> ToggleAsync(
            Guid postId, Guid userId, string type, CancellationToken ct = default)
        {
            var key = (postId, userId, type);
            var added = reactions.Add(key);
            if (!added) reactions.Remove(key);

            return Task.FromResult(new ReactionSummaryDto(
                postId, type, reactions.Count, added));
        }
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public Task NotifyAsync(Guid userId, NotificationType type, string message,
            string? link = null, CancellationToken ct = default)
            => Task.CompletedTask;
    }
}
