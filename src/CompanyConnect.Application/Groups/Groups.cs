using CompanyConnect.Domain.Entities;
using CompanyConnect.Application.Posts;

namespace CompanyConnect.Application.Groups;

public record CreateGroupCommand(string Name, string Description, bool IsPublic);
public record GroupDto(Guid Id, string Name, string Description, bool IsPublic,
    Guid OwnerId, string OwnerName, int MemberCount, bool IsMember, bool IsOwner = false);

public interface IGroupRepository
{
    Task AddAsync(Group group, GroupMember ownerMembership, CancellationToken ct = default);
    Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default);
    Task<IReadOnlyList<GroupDto>> GetAllAsync(Guid userId, CancellationToken ct = default);
    Task<GroupDto?> GetByIdAsync(Guid groupId, Guid userId, CancellationToken ct = default);
    Task<bool> IsMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default);
    Task AddMemberAsync(GroupMember member, CancellationToken ct = default);
}

public class CreateGroupHandler(IGroupRepository groups, ICurrentUser currentUser)
{
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 1000;

    public async Task<GroupDto> HandleAsync(CreateGroupCommand cmd, CancellationToken ct = default)
    {
        var name = cmd.Name?.Trim();
        var description = cmd.Description?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Group name cannot be empty.");
        if (name.Length > MaxNameLength)
            throw new ArgumentException($"Group name cannot exceed {MaxNameLength} characters.");
        if (description.Length > MaxDescriptionLength)
            throw new ArgumentException($"Group description cannot exceed {MaxDescriptionLength} characters.");
        if (await groups.ExistsByNameAsync(name, ct))
            throw new InvalidOperationException("A group with this name already exists.");

        var group = new Group
        {
            OwnerId = currentUser.UserId,
            Name = name,
            Description = description,
            IsPublic = cmd.IsPublic
        };
        var membership = new GroupMember { GroupId = group.Id, UserId = currentUser.UserId };
        await groups.AddAsync(group, membership, ct);

        return new GroupDto(group.Id, group.Name, group.Description, group.IsPublic,
            group.OwnerId, currentUser.DisplayName, 1, true, true);
    }
}

public class GetGroupsHandler(IGroupRepository groups, ICurrentUser currentUser)
{
    public Task<IReadOnlyList<GroupDto>> HandleAsync(CancellationToken ct = default)
        => groups.GetAllAsync(currentUser.UserId, ct);
}

public class GetGroupHandler(IGroupRepository groups, ICurrentUser currentUser)
{
    public async Task<GroupDto> HandleAsync(Guid groupId, CancellationToken ct = default)
    {
        if (groupId == Guid.Empty)
            throw new ArgumentException("Group ID is required.");

        return await groups.GetByIdAsync(groupId, currentUser.UserId, ct)
            ?? throw new KeyNotFoundException("Group not found.");
    }
}

public class JoinGroupHandler(IGroupRepository groups, ICurrentUser currentUser)
{
    public async Task<GroupDto> HandleAsync(Guid groupId, CancellationToken ct = default)
    {
        if (groupId == Guid.Empty)
            throw new ArgumentException("Group ID is required.");

        var group = await groups.GetByIdAsync(groupId, currentUser.UserId, ct)
            ?? throw new KeyNotFoundException("Group not found.");
        if (!group.IsPublic)
            throw new ArgumentException("Private groups require an invitation.");
        if (group.IsMember)
            return group;

        await groups.AddMemberAsync(
            new GroupMember { GroupId = groupId, UserId = currentUser.UserId }, ct);
        return group with { MemberCount = group.MemberCount + 1, IsMember = true };
    }
}
