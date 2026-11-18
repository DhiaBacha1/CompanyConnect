using System.Net;

namespace CompanyConnect.Web;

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
    List<DailyPointDto> Daily,
    List<GroupActivityDto> TopGroups,
    List<ContributorDto> TopContributors,
    List<DepartmentStatDto> Departments);

public record AdminUserDto(
    Guid Id,
    string DisplayName,
    string Email,
    string Department,
    string JobTitle,
    DateTime CreatedAt,
    DateTime? LastSeenAt,
    int Posts,
    bool IsAdmin);

public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize);

// Small helper types used by the chart components.
public record ChartSeries(string Name, IReadOnlyList<int> Values, string Color);
public record BarItem(string Label, int Value, string? Sub = null);

public class AdminApiClient(HttpClient http)
{
    public Task<AdminOverviewDto?> GetOverviewAsync(int days, CancellationToken cancellationToken = default)
        => http.GetFromJsonOrDefaultAsync<AdminOverviewDto>($"api/admin/overview?days={days}", cancellationToken);

    public Task<PagedResult<AdminUserDto>?> GetUsersAsync(
        string? search, int page, int pageSize, CancellationToken cancellationToken = default)
        => http.GetFromJsonOrDefaultAsync<PagedResult<AdminUserDto>>(
            $"api/admin/users?search={Uri.EscapeDataString(search ?? "")}&page={page}&pageSize={pageSize}",
            cancellationToken);

    // Returns null on success, or an error message.
    public async Task<string?> SetAdminAsync(Guid userId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var response = await http.PutAsJsonAsync($"api/admin/users/{userId}/admin", new { isAdmin }, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.StatusCode == HttpStatusCode.Forbidden)
            return "You do not have permission to do this.";
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonOrDefaultAsync<PostsApiClient.ErrorBody>(cancellationToken);
        return body?.Error ?? "Could not change the role.";
    }
}