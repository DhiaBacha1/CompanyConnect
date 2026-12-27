using System.Net;

namespace CompanyConnect.Web;

public record KudosDto(
    Guid Id, Guid SenderId, string SenderName, Guid RecipientId, string RecipientName,
    string Badge, string Message, DateTime CreatedAt);
public record KudosBadgeCountDto(string Badge, int Count);
public record KudosSummaryDto(int Total, List<KudosBadgeCountDto> Badges);

public record NewColleagueDto(Guid Id, string DisplayName, string JobTitle, string Department, DateTime JoinedAt);
public record HomeDto(
    List<EventDto> UpcomingEvents, List<NewColleagueDto> NewColleagues, List<KudosDto> LatestKudos,
    LeaderboardRowDto? QuizLeader);

public static class KudosBadges
{
    public static readonly (string Value, string Label, string Emoji)[] All =
    [
        ("TeamPlayer", "Team player", "🤝"),
        ("CustomerHero", "Customer hero", "🎧"),
        ("ProblemSolver", "Problem solver", "🧩"),
        ("GreatIdea", "Great idea", "💡"),
        ("ExtraMile", "Extra mile", "🚀"),
        ("GoodVibes", "Good vibes", "🌟")
    ];

    public static (string Value, string Label, string Emoji) Find(string value)
        => All.FirstOrDefault(b => b.Value == value) is { Value: not null } found ? found : (value, value, "⭐");
}

public class KudosApiClient(HttpClient http)
{
    public Task<HomeDto?> GetHomeAsync() => http.GetFromJsonOrDefaultAsync<HomeDto>("api/home");

    public Task<PagedResult<KudosDto>?> GetWallAsync(Guid? userId, int page, int pageSize)
        => http.GetFromJsonOrDefaultAsync<PagedResult<KudosDto>>(
            $"api/kudos?page={page}&pageSize={pageSize}{(userId is null ? "" : $"&userId={userId}")}");

    public Task<KudosSummaryDto?> GetSummaryAsync(Guid userId)
        => http.GetFromJsonOrDefaultAsync<KudosSummaryDto>($"api/kudos/summary/{userId}");

    // The methods below return null on success, or an error message.

    public async Task<string?> SendAsync(Guid recipientId, string badge, string message)
        => await ReadErrorAsync(
            await http.PostAsJsonAsync("api/kudos", new { recipientId, badge, message }), "Could not send the kudos.");

    public async Task<string?> DeleteAsync(Guid id)
        => await ReadErrorAsync(await http.DeleteAsync($"api/kudos/{id}"), "Could not remove the kudos.");

    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response, string fallback)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonOrDefaultAsync<PostsApiClient.ErrorBody>();
        return body?.Error ?? fallback;
    }
}
