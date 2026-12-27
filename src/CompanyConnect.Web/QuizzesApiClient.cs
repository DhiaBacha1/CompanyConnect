using System.Net;

namespace CompanyConnect.Web;

public record QuizSummaryDto(
    Guid Id, string Title, string Description, Guid AuthorId, string AuthorName, DateTime CreatedAt,
    int Questions, int MaxPoints, int Players, bool Started, int? MyPoints);
public record PlayOptionDto(Guid Id, string Text);
public record PlayQuestionDto(Guid Id, string Text, List<PlayOptionDto> Options);
public record QuizPlayDto(DateTime StartedAt, List<PlayQuestionDto> Questions);
public record ReviewOptionDto(Guid Id, string Text, bool IsCorrect, bool IsMine);
public record ReviewQuestionDto(string Text, List<ReviewOptionDto> Options);
public record LeaderboardRowDto(int Rank, Guid UserId, string DisplayName, int Points, int Quizzes, int DurationSeconds);
public record LeaderboardDto(List<LeaderboardRowDto> Top, LeaderboardRowDto? Me, int Players);
public record QuizDetailsDto(QuizSummaryDto Quiz, LeaderboardDto Leaderboard, List<ReviewQuestionDto>? Review);
public record NewOptionRequest(string Text, bool IsCorrect);
public record NewQuestionRequest(string Text, List<NewOptionRequest> Options);
public record CreateQuizRequest(string Title, string Description, List<NewQuestionRequest> Questions);
public record QuizAnswerRequest(Guid QuestionId, Guid OptionId);

public class QuizzesApiClient(HttpClient http)
{
    private record CreatedBody(Guid Id);

    public async Task<List<QuizSummaryDto>> GetQuizzesAsync()
        => await http.GetFromJsonOrDefaultAsync<List<QuizSummaryDto>>("api/quizzes") ?? [];

    public Task<LeaderboardDto?> GetLeaderboardAsync(bool allTime)
        => http.GetFromJsonOrDefaultAsync<LeaderboardDto>($"api/quizzes/leaderboard?period={(allTime ? "all" : "month")}");

    // Null when the quiz does not exist.
    public async Task<QuizDetailsDto?> GetQuizAsync(Guid id)
    {
        try
        {
            return await http.GetFromJsonOrDefaultAsync<QuizDetailsDto>($"api/quizzes/{id}");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<(Guid? Id, string? Error)> CreateAsync(CreateQuizRequest request)
    {
        var (created, error) = await ReadAsync<CreatedBody>(
            await http.PostAsJsonAsync("api/quizzes", request), "Could not publish the quiz.");
        return (created?.Id, error);
    }

    public async Task<(QuizPlayDto? Play, string? Error)> StartAsync(Guid id)
        => await ReadAsync<QuizPlayDto>(
            await http.PostAsync($"api/quizzes/{id}/start", null), "Could not start the quiz.");

    public async Task<(QuizDetailsDto? Result, string? Error)> SubmitAsync(Guid id, List<QuizAnswerRequest> answers)
        => await ReadAsync<QuizDetailsDto>(
            await http.PostAsJsonAsync($"api/quizzes/{id}/submit", new { answers }), "Could not send your answers.");

    // Returns null on success, or an error message.
    public async Task<string?> DeleteAsync(Guid id)
        => await ReadErrorAsync(await http.DeleteAsync($"api/quizzes/{id}"), "Could not delete the quiz.");

    private static async Task<(T? Value, string? Error)> ReadAsync<T>(HttpResponseMessage response, string fallback)
        where T : class
    {
        var error = await ReadErrorAsync(response, fallback);
        return error is null ? (await response.Content.ReadFromJsonOrDefaultAsync<T>(), null) : (null, error);
    }

    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response, string fallback)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonOrDefaultAsync<PostsApiClient.ErrorBody>();
        return body?.Error ?? fallback;
    }
}
