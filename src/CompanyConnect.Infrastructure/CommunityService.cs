using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Community;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using CompanyConnect.Application.Groups;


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

        // Keep a trace of the departure: the group statistics need it.
        db.GroupDepartures.Add(new GroupDeparture
        {
            GroupId = groupId,
            UserId = userId,
            MemberSince = membership.JoinedAt,
            LeftAt = DateTime.UtcNow,
            Reason = GroupDepartureReason.Removed
        });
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

        // Keep a trace of the departure: the group statistics need it.
        db.GroupDepartures.Add(new GroupDeparture
        {
            GroupId = groupId,
            UserId = userId,
            MemberSince = membership.JoinedAt,
            LeftAt = DateTime.UtcNow,
            Reason = GroupDepartureReason.Left
        });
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

    // =====================================================================
    //  Group settings
    // =====================================================================

    public async Task<GroupDto> UpdateGroupAsync(
        Guid groupId, string name, string description, bool isPublic, CancellationToken ct = default)
    {
        await EnsureOwnerAsync(groupId, ct);

        var cleanName = name?.Trim();
        var cleanDescription = description?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(cleanName))
            throw new ArgumentException("Group name cannot be empty.");
        if (cleanName.Length > CreateGroupHandler.MaxNameLength)
            throw new ArgumentException($"Group name cannot exceed {CreateGroupHandler.MaxNameLength} characters.");
        if (cleanDescription.Length > CreateGroupHandler.MaxDescriptionLength)
            throw new ArgumentException($"Group description cannot exceed {CreateGroupHandler.MaxDescriptionLength} characters.");
        if (await db.Groups.AnyAsync(g => g.Id != groupId && g.Name == cleanName, ct))
            throw new ArgumentException("A group with this name already exists.");

        var group = await db.Groups.FirstAsync(g => g.Id == groupId, ct);
        group.Name = cleanName;
        group.Description = cleanDescription;
        group.IsPublic = isPublic;
        await db.SaveChangesAsync(ct);

        var userId = currentUser.UserId;
        return await db.Groups.AsNoTracking()
            .Where(g => g.Id == groupId)
            .Select(g => new GroupDto(
                g.Id,
                g.Name,
                g.Description,
                g.IsPublic,
                g.OwnerId,
                g.Owner!.DisplayName,
                db.GroupMembers.Count(m => m.GroupId == g.Id),
                db.GroupMembers.Any(m => m.GroupId == g.Id && m.UserId == userId),
                g.OwnerId == userId))
            .SingleAsync(ct);
    }

    // Permanently deletes a group and everything that belongs to it, in one transaction.
    public async Task DeleteGroupAsync(Guid groupId, CancellationToken ct = default)
    {
        await EnsureOwnerAsync(groupId, ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var postIds = await db.Posts.Where(p => p.GroupId == groupId)
            .Select(p => p.Id).ToListAsync(ct);

        if (postIds.Count > 0)
        {
            var commentIds = await db.Comments.Where(c => postIds.Contains(c.PostId))
                .Select(c => c.Id).ToListAsync(ct);

            // Open reports about this content no longer need a moderator.
            await db.ContentReports
                .Where(r => r.Status == ReportStatus.Open &&
                    ((r.TargetType == ReportTargetType.Post && postIds.Contains(r.TargetId)) ||
                     (r.TargetType == ReportTargetType.Comment && commentIds.Contains(r.TargetId))))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, ReportStatus.ActionTaken)
                    .SetProperty(r => r.Resolution, "The group was deleted.")
                    .SetProperty(r => r.ResolvedAt, (DateTime?)DateTime.UtcNow), ct);

            await db.Reactions.Where(r => postIds.Contains(r.PostId)).ExecuteDeleteAsync(ct);
            await db.Comments.Where(c => postIds.Contains(c.PostId)).ExecuteDeleteAsync(ct);
            await db.Posts.Where(p => p.GroupId == groupId).ExecuteDeleteAsync(ct);
        }

        await db.SocialEvents.Where(e => e.GroupId == groupId).ExecuteDeleteAsync(ct);   // and their attendees
        await db.GroupInvitations.Where(i => i.GroupId == groupId).ExecuteDeleteAsync(ct);
        await db.GroupMembers.Where(m => m.GroupId == groupId).ExecuteDeleteAsync(ct);

        // Notifications that pointed to the group (invitations...) would lead nowhere.
        var link = $"/groups/{groupId}";
        await db.Notifications.Where(n => n.Link == link).ExecuteDeleteAsync(ct);
        var postLinks = postIds.Select(PostLinks.For).ToList();
        if (postLinks.Count > 0)
            await db.Notifications.Where(n => n.Link != null && postLinks.Contains(n.Link)).ExecuteDeleteAsync(ct);

        await db.Groups.Where(g => g.Id == groupId).ExecuteDeleteAsync(ct);

        await transaction.CommitAsync(ct);
    }

    public async Task TransferOwnershipAsync(Guid groupId, Guid newOwnerId, CancellationToken ct = default)
    {
        await EnsureOwnerAsync(groupId, ct);

        if (newOwnerId == currentUser.UserId)
            throw new ArgumentException("You already own this group.");
        if (!await db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == newOwnerId, ct))
            throw new ArgumentException("The new owner must already be a member of the group.");

        var group = await db.Groups.FirstAsync(g => g.Id == groupId, ct);
        group.OwnerId = newOwnerId;
        await db.SaveChangesAsync(ct);
    }
}