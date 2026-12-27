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

public record FeatureUsageDto(string Feature, int Current, int Previous);
public record NamedCountDto(string Name, int Count);
public record DepartmentParticipationDto(string Department, int Users, int ActiveUsers);
public record CohortDto(DateOnly WeekStart, int Size, List<int?> Retained);
public record AdminEngagementDto(
    int Days, int StickinessPercent, int ActiveUsers, int Contributors, int InactiveUsers, int Posts,
    int UnansweredPosts, int? MedianFirstResponseMinutes, List<FeatureUsageDto> Features,
    List<NamedCountDto> KudosByBadge, List<DepartmentParticipationDto> Departments,
    List<CohortDto> Cohorts, List<List<int>> Heatmap);

public record AdminUserDto(
    Guid Id, string DisplayName, string Email, string Department, string JobTitle,
    DateTime CreatedAt, DateTime? LastSeenAt, int Posts, bool IsAdmin, bool IsDeactivated);

public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize);

public record ReportDto(
    Guid Id,
    string TargetType,
    Guid TargetId,
    string Reason,
    string Details,
    string ReporterName,
    DateTime CreatedAt,
    string Status,
    string? Resolution,
    DateTime? ResolvedAt,
    bool TargetExists,
    bool TargetHidden,
    Guid? TargetAuthorId,
    string? TargetAuthorName,
    string? TargetContent,
    int OpenReports);

public record CountDto(int Count);

// Small helper types used by the chart components.
public record ChartSeries(string Name, IReadOnlyList<int> Values, string Color);
public record BarItem(string Label, int Value, string? Sub = null);

public class AdminApiClient(HttpClient http)
{
    public Task<AdminOverviewDto?> GetOverviewAsync(int days, CancellationToken cancellationToken = default)
        => http.GetFromJsonOrDefaultAsync<AdminOverviewDto>($"api/admin/overview?days={days}", cancellationToken);

    public Task<AdminEngagementDto?> GetEngagementAsync(int days)
        => http.GetFromJsonOrDefaultAsync<AdminEngagementDto>($"api/admin/engagement?days={days}");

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
    // Returns null on success, or an error message.
    public async Task<string?> SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken = default)
    {
        var response = await http.PutAsJsonAsync($"api/admin/users/{userId}/active", new { isActive }, cancellationToken);
        return await ReadErrorAsync(response, "Could not change the account status.", cancellationToken);
    }

    public Task<PagedResult<ReportDto>?> GetReportsAsync(
        bool openOnly, int page, int pageSize, CancellationToken cancellationToken = default)
        => http.GetFromJsonOrDefaultAsync<PagedResult<ReportDto>>(
            $"api/admin/reports?status={(openOnly ? "open" : "resolved")}&page={page}&pageSize={pageSize}",
            cancellationToken);

    public async Task<int> GetOpenReportCountAsync(CancellationToken cancellationToken = default)
    {
        var result = await http.GetFromJsonOrDefaultAsync<CountDto>("api/admin/reports/open-count", cancellationToken);
        return result?.Count ?? 0;
    }

    // action: "dismiss", "hide", "delete" or "restore". Returns null on success, or an error message.
    public async Task<string?> ResolveReportAsync(Guid reportId, string action, CancellationToken cancellationToken = default)
    {
        var response = await http.PostAsJsonAsync($"api/admin/reports/{reportId}/resolve", new { action }, cancellationToken);
        return await ReadErrorAsync(response, "Could not complete the moderation action.", cancellationToken);
    }

    private static async Task<string?> ReadErrorAsync(
        HttpResponseMessage response, string fallback, CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.StatusCode == HttpStatusCode.Forbidden)
            return "You do not have permission to do this.";
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonOrDefaultAsync<PostsApiClient.ErrorBody>(cancellationToken);
        return body?.Error ?? fallback;
    }
}