using CompanyConnect.Application.Groups;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;

namespace CompanyConnect.Tests;

public class GroupsTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly FakeUser User = new(UserId, "Test User");

    [Fact]
    public async Task CreateGroup_TrimsValuesAndAddsOwnerAsMember()
    {
        var repository = new FakeGroupRepository();
        var result = await new CreateGroupHandler(repository, User)
            .HandleAsync(new CreateGroupCommand("  Engineering  ", "  Team group  ", true));

        Assert.Equal("Engineering", result.Name);
        Assert.Equal("Team group", result.Description);
        Assert.True(result.IsMember);
        Assert.Single(repository.Groups);
        Assert.Single(repository.Members);
    }

    [Fact]
    public async Task CreateGroup_RejectsEmptyName()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new CreateGroupHandler(new FakeGroupRepository(), User)
                .HandleAsync(new CreateGroupCommand("  ", "Description", true)));
    }

    [Fact]
    public async Task JoinGroup_AllowsPublicGroup()
    {
        var groupId = Guid.NewGuid();
        var repository = new FakeGroupRepository
        {
            Group = new GroupDto(groupId, "Public", "Description", true,
                Guid.NewGuid(), "Owner", 1, false)
        };

        var result = await new JoinGroupHandler(repository, User).HandleAsync(groupId);

        Assert.True(result.IsMember);
        Assert.Equal(2, result.MemberCount);
        Assert.Single(repository.Members);
    }

    [Fact]
    public async Task JoinGroup_RejectsPrivateGroup()
    {
        var groupId = Guid.NewGuid();
        var repository = new FakeGroupRepository
        {
            Group = new GroupDto(groupId, "Private", "Description", false,
                Guid.NewGuid(), "Owner", 1, false)
        };

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new JoinGroupHandler(repository, User).HandleAsync(groupId));
    }

    private sealed class FakeUser(Guid userId, string displayName) : ICurrentUser
    {
        public Guid UserId { get; } = userId;
        public string DisplayName { get; } = displayName;
    }

    private sealed class FakeGroupRepository : IGroupRepository
    {
        public List<Group> Groups { get; } = [];
        public List<GroupMember> Members { get; } = [];
        public GroupDto? Group { get; init; }

        public Task AddAsync(Group group, GroupMember ownerMembership, CancellationToken ct = default)
        {
            Groups.Add(group);
            Members.Add(ownerMembership);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default)
            => Task.FromResult(Groups.Any(g => g.Name == name));

        public Task<IReadOnlyList<GroupDto>> GetAllAsync(Guid userId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<GroupDto>>([]);

        public Task<GroupDto?> GetByIdAsync(Guid groupId, Guid userId, CancellationToken ct = default)
            => Task.FromResult(Group);

        public Task<bool> IsMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default)
            => Task.FromResult(false);

        public Task AddMemberAsync(GroupMember member, CancellationToken ct = default)
        {
            Members.Add(member);
            return Task.CompletedTask;
        }
    }
}
