using CompanyConnect.Application.Groups;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;

namespace CompanyConnect.Tests;

public class GroupInvitationsTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid TargetId = Guid.NewGuid();
    private static readonly Guid GroupId = Guid.NewGuid();

    [Fact]
    public async Task Invite_AddsInvitationForExistingUser()
    {
        var repository = new FakeInvitationRepository(OwnerId, TargetId, "target@company.local");

        await new InviteToGroupHandler(repository, new FakeUser(OwnerId), new FakeNotificationService())
            .HandleAsync(new InviteToGroupCommand(GroupId, " target@company.local "));

        Assert.Single(repository.Invitations);
        Assert.Equal(TargetId, repository.Invitations[0].InvitedUserId);
    }

    [Fact]
    public async Task Invite_RejectsNonOwner()
    {
        var repository = new FakeInvitationRepository(OwnerId, TargetId, "target@company.local");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            new InviteToGroupHandler(repository, new FakeUser(TargetId), new FakeNotificationService())
                .HandleAsync(new InviteToGroupCommand(GroupId, "target@company.local")));
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public Task NotifyAsync(Guid userId, NotificationType type, string message,
            string? link = null, CancellationToken ct = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task AcceptInvitation_AddsMember()
    {
        var repository = new FakeInvitationRepository(OwnerId, TargetId, "target@company.local");
        var invitation = new GroupInvitation
        {
            GroupId = GroupId,
            InvitedUserId = TargetId,
            InvitedByUserId = OwnerId
        };
        repository.Invitations.Add(invitation);

        await new RespondToGroupInvitationHandler(repository, new FakeUser(TargetId))
            .HandleAsync(invitation.Id, true);

        Assert.Equal(GroupInvitationStatus.Accepted, invitation.Status);
        Assert.Contains(repository.Members, m => m.UserId == TargetId);
    }

    private sealed class FakeUser(Guid userId) : ICurrentUser
    {
        public Guid UserId { get; } = userId;
        public string DisplayName => "Test User";
    }

    private sealed class FakeInvitationRepository(Guid ownerId, Guid targetId, string email)
        : IGroupInvitationRepository
    {
        public List<GroupInvitation> Invitations { get; } = [];
        public List<GroupMember> Members { get; } = [];

        public Task<bool> IsOwnerAsync(Guid groupId, Guid userId, CancellationToken ct = default)
            => Task.FromResult(userId == ownerId);

        public Task<Guid?> FindUserIdByEmailAsync(string requestedEmail, CancellationToken ct = default)
            => Task.FromResult<Guid?>(string.Equals(requestedEmail, email, StringComparison.OrdinalIgnoreCase)
                ? targetId : null);

        public Task<bool> IsMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default)
            => Task.FromResult(Members.Any(m => m.GroupId == groupId && m.UserId == userId));

        public Task<bool> HasPendingAsync(Guid groupId, Guid userId, CancellationToken ct = default)
            => Task.FromResult(Invitations.Any(i => i.GroupId == groupId &&
                i.InvitedUserId == userId && i.Status == GroupInvitationStatus.Pending));

        public Task AddAsync(GroupInvitation invitation, CancellationToken ct = default)
        {
            Invitations.Add(invitation);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<GroupInvitationDto>> GetPendingForUserAsync(
            Guid userId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<GroupInvitationDto>>([]);

        public Task<bool> RespondAsync(Guid invitationId, Guid userId, bool accept, CancellationToken ct = default)
        {
            var invitation = Invitations.FirstOrDefault(i => i.Id == invitationId &&
                i.InvitedUserId == userId && i.Status == GroupInvitationStatus.Pending);
            if (invitation is null) return Task.FromResult(false);
            if (accept) Members.Add(new GroupMember { GroupId = invitation.GroupId, UserId = userId });
            invitation.Status = accept ? GroupInvitationStatus.Accepted : GroupInvitationStatus.Rejected;
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<GroupMemberDto>?> GetMembersAsync(
            Guid groupId, Guid userId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<GroupMemberDto>?>([]);
    }
}
