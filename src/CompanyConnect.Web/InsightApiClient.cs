namespace CompanyConnect.Web;

public record GroupDailyPointDto(DateOnly Date, int Posts, int Comments, int Reactions, int ActiveMembers, int Members);
public record GroupContributorDto(Guid UserId, string DisplayName, int Posts, int Comments);
public record GroupTopPostDto(Guid PostId, Guid AuthorId, string AuthorName, string Excerpt, DateTime CreatedAt, int Reactions, int Comments);
public record SilentMemberDto(Guid UserId, string DisplayName, DateTime JoinedAt);
public record InvitationStatsDto(int Sent, int Accepted, int Declined, int Pending);

public record GroupInsightsDto(
    Guid GroupId,
    string GroupName,
    int Days,
    int Members,
    int NewMembers,
    int Departures,
    int ActiveMembers7,
    int ActiveMembers30,
    TrendDto Posts,
    TrendDto Comments,
    TrendDto Reactions,
    double AvgEngagementPerPost,
    int SilentMembersCount,
    List<GroupDailyPointDto> Daily,
    List<int> ActivityByHour,
    List<int> ActivityByWeekday,
    List<GroupContributorDto> TopContributors,
    List<TagCountDto> TopTags,
    List<GroupTopPostDto> TopPosts,
    List<SilentMemberDto> SilentMembers,
    InvitationStatsDto Invitations);

public record AdminGroupRowDto(
    Guid Id,
    string Name,
    bool IsPublic,
    string OwnerName,
    DateTime CreatedAt,
    int Members,
    int NewMembers,
    int Posts,
    int Comments,
    int Reactions,
    int ActiveMembers,
    int OpenReports,
    DateTime? LastActivityAt,
    string Health);

public record AdminGroupsOverviewDto(
    int Days,
    int TotalGroups,
    int PublicGroups,
    int PrivateGroups,
    int ActiveGroups,
    int QuietGroups,
    int DormantGroups,
    int GroupsWithReports,
    int TotalMemberships,
    List<AdminGroupRowDto> Groups);

public class InsightsApiClient(HttpClient http)
{
    public Task<GroupInsightsDto?> GetGroupInsightsAsync(
        Guid groupId, int days, CancellationToken cancellationToken = default)
        => http.GetFromJsonOrDefaultAsync<GroupInsightsDto>(
            $"api/groups/{groupId}/insights?days={days}", cancellationToken);

    public Task<AdminGroupsOverviewDto?> GetAdminGroupsAsync(
        int days, CancellationToken cancellationToken = default)
        => http.GetFromJsonOrDefaultAsync<AdminGroupsOverviewDto>(
            $"api/admin/groups?days={days}", cancellationToken);
}