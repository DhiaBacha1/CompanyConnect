using CompanyConnect.Application.Events;
using CompanyConnect.Application.Quizzes;
using CompanyConnect.Application.Recognition;

namespace CompanyConnect.Application.Home;

public record NewColleagueDto(Guid Id, string DisplayName, string JobTitle, string Department, DateTime JoinedAt);

// What is going on in the community, shown beside the feed.
public record HomeDto(
    IReadOnlyList<EventDto> UpcomingEvents,
    IReadOnlyList<NewColleagueDto> NewColleagues,
    IReadOnlyList<KudosDto> LatestKudos,
    LeaderboardRowDto? QuizLeader);

public interface IHomeService
{
    Task<HomeDto> GetAsync(CancellationToken ct = default);
}
