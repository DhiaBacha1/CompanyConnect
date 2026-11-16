using CompanyConnect.Application.Groups;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public class GroupRepository(AppDbContext db) : IGroupRepository
{
    public async Task AddAsync(Group group, GroupMember ownerMembership, CancellationToken ct = default)
    {
        db.Groups.Add(group);
        db.GroupMembers.Add(ownerMembership);
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default)
        => db.Groups.AnyAsync(g => g.Name == name, ct);

    public async Task<IReadOnlyList<GroupDto>> GetAllAsync(Guid userId, CancellationToken ct = default)
        => await db.Groups.AsNoTracking()
            .OrderBy(g => g.Name)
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
            .ToListAsync(ct);

    public Task<GroupDto?> GetByIdAsync(Guid groupId, Guid userId, CancellationToken ct = default)
        => db.Groups.AsNoTracking()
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
            .SingleOrDefaultAsync(ct);

    public Task<bool> IsMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default)
        => db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == userId, ct);

    public async Task AddMemberAsync(GroupMember member, CancellationToken ct = default)
    {
        db.GroupMembers.Add(member);
        await db.SaveChangesAsync(ct);
    }
}
