using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Community;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class CommunityService(AppDbContext db, ICurrentUser currentUser) : ICommunityService
{
    // =====================================================================
    //  People directory
    // =====================================================================

    public async Task<PagedResult<PersonDto>> SearchPeopleAsync(
        string? search, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        // Deactivated accounts do not show up in the directory.
        var now = DateTimeOffset.UtcNow;
        var deactivated = db.Users
            .Where(u => u.LockoutEnabled && u.LockoutEnd > now)
            .Select(u => u.Id);

        var query = db.DomainUsers.AsNoTracking().Where(u => !deactivated.Contains(u.Id));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u =>
                u.DisplayName.Contains(term) ||
                u.Email.Contains(term) ||
                u.Department.Contains(term) ||
                u.JobTitle.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(u => u.DisplayName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new PersonDto(u.Id, u.DisplayName, u.Email, u.Department, u.JobTitle))
            .ToListAsync(ct);

        return new PagedResult<PersonDto>(items, total, page, pageSize);
    }

    // =====================================================================
    //  Group management
    // =====================================================================

    public async Task<IReadOnlyList<PendingInvitationDto>> GetPendingInvitationsAsync(
        Guid groupId, CancellationToken ct = default)
    {
        await EnsureOwnerAsync(groupId, ct);

        return await db.GroupInvitations.AsNoTracking()
            .Where(i => i.GroupId == groupId && i.Status == GroupInvitationStatus.Pending)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new PendingInvitationDto(
                i.Id, i.InvitedUserId, i.InvitedUser!.DisplayName, i.InvitedUser.Email, i.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task CancelInvitationAsync(Guid groupId, Guid invitationId, CancellationToken ct = default)
    {
        await EnsureOwnerAsync(groupId, ct);

        var invitation = await db.GroupInvitations.FirstOrDefaultAsync(i =>
                i.Id == invitationId &&
                i.GroupId == groupId &&
                i.Status == GroupInvitationStatus.Pending, ct)
            ?? throw new KeyNotFoundException("Invitation not found or already answered.");

        db.GroupInvitations.Remove(invitation);
        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default)
    {
        await EnsureOwnerAsync(groupId, ct);
        if (userId == currentUser.UserId)
            throw new ArgumentException("The owner cannot be removed from the group.");

        var membership = await db.GroupMembers.FirstOrDefaultAsync(
                m => m.GroupId == groupId && m.UserId == userId, ct)
            ?? throw new KeyNotFoundException("This person is not a member of the group.");

        db.GroupMembers.Remove(membership);
        await db.SaveChangesAsync(ct);
    }

    public async Task LeaveGroupAsync(Guid groupId, CancellationToken ct = default)
    {
        var userId = currentUser.UserId;

        if (await db.Groups.AnyAsync(g => g.Id == groupId && g.OwnerId == userId, ct))
            throw new ArgumentException("The owner cannot leave the group.");

        var membership = await db.GroupMembers.FirstOrDefaultAsync(
                m => m.GroupId == groupId && m.UserId == userId, ct)
            ?? throw new KeyNotFoundException("You are not a member of this group.");

        db.GroupMembers.Remove(membership);
        await db.SaveChangesAsync(ct);
    }

    // =====================================================================
    //  Notifications
    // =====================================================================

    public Task MarkAllNotificationsReadAsync(CancellationToken ct = default)
    {
        var userId = currentUser.UserId;
        return db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);
    }

    // =====================================================================
    //  Helpers
    // =====================================================================

    private async Task EnsureOwnerAsync(Guid groupId, CancellationToken ct)
    {
        var ownerId = await db.Groups.AsNoTracking()
            .Where(g => g.Id == groupId)
            .Select(g => (Guid?)g.OwnerId)
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Group not found.");

        if (ownerId != currentUser.UserId)
            throw new UnauthorizedAccessException("Only the group owner can do this.");
    }
}