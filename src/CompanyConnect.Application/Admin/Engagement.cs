namespace CompanyConnect.Application.Admin;

public record FeatureUsageDto(string Feature, int Current, int Previous);
public record NamedCountDto(string Name, int Count);
public record DepartmentParticipationDto(string Department, int Users, int ActiveUsers);

// Retained[k] = how many of the cohort were active in week k after the week they joined (null: still to come).
public record CohortDto(DateOnly WeekStart, int Size, IReadOnlyList<int?> Retained);

public record AdminEngagementDto(
    int Days,
    int StickinessPercent,          // average daily active users / active users of the last 30 days
    int ActiveUsers,
    int Contributors,               // active users who also wrote, reacted, voted or thanked someone
    int InactiveUsers,              // joined more than 30 days ago, and not seen for 30 days
    int Posts,
    int UnansweredPosts,            // neither comment nor reaction from somebody else
    int? MedianFirstResponseMinutes,
    IReadOnlyList<FeatureUsageDto> Features,
    IReadOnlyList<NamedCountDto> KudosByBadge,
    IReadOnlyList<DepartmentParticipationDto> Departments,
    IReadOnlyList<CohortDto> Cohorts,
    IReadOnlyList<IReadOnlyList<int>> Heatmap);   // 7 days (Monday first) x 24 hours, UTC

public interface IEngagementAnalyticsService
{
    Task<AdminEngagementDto> GetAsync(int days, CancellationToken ct = default);
}
