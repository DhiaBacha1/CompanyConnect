using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;

namespace CompanyConnect.Tests;

public class GroupPostsTests
{
    private static readonly Guid GroupId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly FakeUser User = new(UserId, "Test User");

    [Fact]
    public async Task CreateGroupPost_AllowsMemberAndSetsGroupId()
    {
        var repository = new FakePostRepository { IsMember = true };

        var result = await new CreateGroupPostHandler(repository, User)
            .HandleAsync(new CreateGroupPostCommand(GroupId, "  Group message  "));

        Assert.Equal("Group message", result.Content);
        Assert.Equal(GroupId, result.GroupId);
        Assert.Single(repository.Posts);
    }

    [Fact]
    public async Task CreateGroupPost_RejectsNonMember()
    {
        var repository = new FakePostRepository { IsMember = false };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            new CreateGroupPostHandler(repository, User)
                .HandleAsync(new CreateGroupPostCommand(GroupId, "Group message")));
    }

    private sealed class FakeUser(Guid userId, string displayName) : ICurrentUser
    {
        public Guid UserId { get; } = userId;
        public string DisplayName { get; } = displayName;
    }

    private sealed class FakePostRepository : IPostRepository
    {
        public bool IsMember { get; init; }
        public List<Post> Posts { get; } = [];

        public Task AddAsync(Post post, CancellationToken ct = default)
        {
            Posts.Add(post);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<PostDto>> GetFeedAsync(int page, int pageSize, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<PostDto>>([]);

        public Task<IReadOnlyList<PostDto>> GetGroupFeedAsync(Guid groupId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<PostDto>>([]);

        public Task<bool> IsGroupMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default)
            => Task.FromResult(IsMember);

        public Task<bool> CanAccessGroupAsync(Guid groupId, Guid userId, CancellationToken ct = default)
            => Task.FromResult(IsMember);
    }
}
