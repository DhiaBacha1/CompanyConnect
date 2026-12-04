using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Engagement;

namespace CompanyConnect.Application.Insights;

public record GroupDailyPointDto(
    DateOnly Date, int Posts, int Comments, int Reactions, int ActiveMembers, int Members);

public record GroupContributorDto(Guid UserId, string DisplayName, int Posts, int Comments);

public record GroupTopPostDto(
    Guid PostId, Guid AuthorId, string AuthorName, string Excerpt, DateTime CreatedAt, int Reactions, int Comments);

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
    IReadOnlyList<GroupDailyPointDto> Daily,
    IReadOnlyList<int> ActivityByHour,        // 24 values, UTC
    IReadOnlyList<int> ActivityByWeekday,     // 7 values, Monday first
    IReadOnlyList<GroupContributorDto> TopContributors,
    IReadOnlyList<TagCountDto> TopTags,
    IReadOnlyList<GroupTopPostDto> TopPosts,
    IReadOnlyList<SilentMemberDto> SilentMembers,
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
    string Health);                            // "Active", "Quiet" or "Dormant"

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
    IReadOnlyList<AdminGroupRowDto> Groups);

public interface IGroupInsightsService
{
    // The group's owner, or an administrator (asAdmin).
    Task<GroupInsightsDto> GetGroupInsightsAsync(Guid groupId, int days, bool asAdmin, CancellationToken ct = default);

    Task<AdminGroupsOverviewDto> GetAdminOverviewAsync(int days, CancellationToken ct = default);
}