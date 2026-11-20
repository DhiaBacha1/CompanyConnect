namespace CompanyConnect.Application.Admin;

public static class AppRoles
{
    public const string Admin = "Admin";
}

public record TrendDto(int Current, int Previous);

public record DailyPointDto(
    DateOnly Date, int ActiveUsers, int NewUsers, int Posts, int Comments, int Reactions);

public record GroupActivityDto(Guid GroupId, string Name, int Members, int Posts);

public record ContributorDto(Guid UserId, string DisplayName, string Department, int Posts, int Comments);

public record DepartmentStatDto(string Department, int Users, int Posts, int Comments);

public record AdminOverviewDto(
    int Days,
    int TotalUsers,
    int TotalPosts,
    int TotalComments,
    int TotalReactions,
    int TotalGroups,
    int ActiveToday,
    int ActiveLast7Days,
    int ActiveLast30Days,
    TrendDto NewUsers,
    TrendDto Posts,
    TrendDto Comments,
    TrendDto Reactions,
    IReadOnlyList<DailyPointDto> Daily,
    IReadOnlyList<GroupActivityDto> TopGroups,
    IReadOnlyList<ContributorDto> TopContributors,
    IReadOnlyList<DepartmentStatDto> Departments);

public record AdminUserDto(
    Guid Id,
    string DisplayName,
    string Email,
    string Department,
    string JobTitle,
    DateTime CreatedAt,
    DateTime? LastSeenAt,
    int Posts,
    bool IsAdmin,
    bool IsDeactivated);

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public interface IAdminService
{
    Task<AdminOverviewDto> GetOverviewAsync(int days, CancellationToken ct = default);
    Task<PagedResult<AdminUserDto>> GetUsersAsync(
        string? search, int page, int pageSize, CancellationToken ct = default);
    Task SetAdminAsync(Guid userId, bool isAdmin, CancellationToken ct = default);
    Task SetActiveAsync(Guid userId, bool isActive, Guid actingAdminId, CancellationToken ct = default);
}