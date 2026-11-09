using CompanyConnect.Application.Groups;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public class GroupInvitationRepository(AppDbContext db) : IGroupInvitationRepository
{
    public Task<bool> IsOwnerAsync(Guid groupId, Guid userId, CancellationToken ct = default)
        => db.Groups.AnyAsync(g => g.Id == groupId && g.OwnerId == userId, ct);

    public Task<Guid?> FindUserIdByEmailAsync(string email, CancellationToken ct = default)
        => db.DomainUsers
            .Where(u => u.Email.ToLower() == email.ToLower())
            .Select(u => (Guid?)u.Id)
            .SingleOrDefaultAsync(ct);

    public Task<bool> IsMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default)
        => db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == userId, ct);

    public Task<bool> HasPendingAsync(Guid groupId, Guid userId, CancellationToken ct = default)
        => db.GroupInvitations.AnyAsync(i => i.GroupId == groupId &&
            i.InvitedUserId == userId && i.Status == GroupInvitationStatus.Pending, ct);

    public async Task AddAsync(GroupInvitation invitation, CancellationToken ct = default)
    {
        db.GroupInvitations.Add(invitation);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<GroupInvitationDto>> GetPendingForUserAsync(
        Guid userId, CancellationToken ct = default)
        => await db.GroupInvitations.AsNoTracking()
            .Where(i => i.InvitedUserId == userId && i.Status == GroupInvitationStatus.Pending)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new GroupInvitationDto(
                i.Id, i.GroupId, i.Group!.Name, i.InvitedByUser!.DisplayName, i.CreatedAt))
            .ToListAsync(ct);

    public async Task<bool> RespondAsync(
        Guid invitationId, Guid userId, bool accept, CancellationToken ct = default)
    {
        var invitation = await db.GroupInvitations.FirstOrDefaultAsync(i =>
            i.Id == invitationId &&
            i.InvitedUserId == userId &&
            i.Status == GroupInvitationStatus.Pending, ct);
        if (invitation is null)
            return false;

        if (accept && !await db.GroupMembers.AnyAsync(m =>
                m.GroupId == invitation.GroupId && m.UserId == userId, ct))
        {
            db.GroupMembers.Add(new GroupMember
            {
                GroupId = invitation.GroupId,
                UserId = userId
            });
        }

        invitation.Status = accept
            ? GroupInvitationStatus.Accepted
            : GroupInvitationStatus.Rejected;
        invitation.RespondedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<GroupMemberDto>?> GetMembersAsync(
        Guid groupId, Guid userId, CancellationToken ct = default)
    {
        if (!await CanAccessAsync(groupId, userId, ct))
            return null;
        return await GetMembersQuery(groupId, ct);
    }

    private async Task<bool> CanAccessAsync(Guid groupId, Guid userId, CancellationToken ct)
        => await db.Groups.AnyAsync(g => g.Id == groupId &&
            (g.IsPublic || g.OwnerId == userId ||
             db.GroupMembers.Any(m => m.GroupId == groupId && m.UserId == userId)), ct);

    private async Task<IReadOnlyList<GroupMemberDto>> GetMembersQuery(
        Guid groupId, CancellationToken ct)
        => await db.GroupMembers.AsNoTracking()
            .Where(m => m.GroupId == groupId)
            .OrderBy(m => m.JoinedAt)
            .Select(m => new GroupMemberDto(
                m.UserId, m.User!.DisplayName, m.User.Email, m.JoinedAt))
            .ToListAsync(ct);
}
