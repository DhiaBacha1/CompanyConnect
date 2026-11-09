using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Domain.Entities;

namespace CompanyConnect.Application.Groups;

public record InviteToGroupCommand(Guid GroupId, string Email);
public record GroupInvitationDto(Guid Id, Guid GroupId, string GroupName, string InvitedByName, DateTime CreatedAt);
public record GroupMemberDto(Guid UserId, string DisplayName, string Email, DateTime JoinedAt);

public interface IGroupInvitationRepository
{
    Task<bool> IsOwnerAsync(Guid groupId, Guid userId, CancellationToken ct = default);
    Task<Guid?> FindUserIdByEmailAsync(string email, CancellationToken ct = default);
    Task<bool> IsMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default);
    Task<bool> HasPendingAsync(Guid groupId, Guid userId, CancellationToken ct = default);
    Task AddAsync(GroupInvitation invitation, CancellationToken ct = default);
    Task<IReadOnlyList<GroupInvitationDto>> GetPendingForUserAsync(Guid userId, CancellationToken ct = default);
    Task<bool> RespondAsync(Guid invitationId, Guid userId, bool accept, CancellationToken ct = default);
    Task<IReadOnlyList<GroupMemberDto>?> GetMembersAsync(Guid groupId, Guid userId, CancellationToken ct = default);
}

public class InviteToGroupHandler(IGroupInvitationRepository invitations, ICurrentUser currentUser,
    INotificationService notificationService)
{
    public async Task HandleAsync(InviteToGroupCommand cmd, CancellationToken ct = default)
    {
        var email = cmd.Email?.Trim();
        if (cmd.GroupId == Guid.Empty)
            throw new ArgumentException("Group ID is required.");
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.");
        if (!email.Contains('@', StringComparison.Ordinal))
            throw new ArgumentException("A valid email is required.");
        if (!await invitations.IsOwnerAsync(cmd.GroupId, currentUser.UserId, ct))
            throw new UnauthorizedAccessException("Only the group owner can invite members.");

        var userId = await invitations.FindUserIdByEmailAsync(email, ct)
            ?? throw new KeyNotFoundException("User not found.");
        if (userId == currentUser.UserId)
            throw new ArgumentException("You are already the group owner.");
        if (await invitations.IsMemberAsync(cmd.GroupId, userId, ct))
            throw new ArgumentException("User is already a member.");
        if (await invitations.HasPendingAsync(cmd.GroupId, userId, ct))
            throw new ArgumentException("An invitation is already pending.");

        await invitations.AddAsync(new GroupInvitation
        {
            GroupId = cmd.GroupId,
            InvitedUserId = userId,
            InvitedByUserId = currentUser.UserId
        }, ct);
        await notificationService.NotifyAsync(userId, NotificationType.GroupInvitation,
            "You have been invited to join a group.", $"/groups/{cmd.GroupId}", ct);
    }
}

public class GetMyInvitationsHandler(IGroupInvitationRepository invitations, ICurrentUser currentUser)
{
    public Task<IReadOnlyList<GroupInvitationDto>> HandleAsync(CancellationToken ct = default)
        => invitations.GetPendingForUserAsync(currentUser.UserId, ct);
}

public class RespondToGroupInvitationHandler(IGroupInvitationRepository invitations, ICurrentUser currentUser)
{
    public async Task HandleAsync(Guid invitationId, bool accept, CancellationToken ct = default)
    {
        if (invitationId == Guid.Empty)
            throw new ArgumentException("Invitation ID is required.");
        if (!await invitations.RespondAsync(invitationId, currentUser.UserId, accept, ct))
            throw new KeyNotFoundException("Invitation not found or already answered.");
    }
}

public class GetGroupMembersHandler(IGroupInvitationRepository invitations, ICurrentUser currentUser)
{
    public async Task<IReadOnlyList<GroupMemberDto>> HandleAsync(Guid groupId, CancellationToken ct = default)
    {
        if (groupId == Guid.Empty)
            throw new ArgumentException("Group ID is required.");
        return await invitations.GetMembersAsync(groupId, currentUser.UserId, ct)
            ?? throw new UnauthorizedAccessException("You cannot access this group.");
    }
}
