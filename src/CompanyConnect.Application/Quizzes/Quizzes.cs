namespace CompanyConnect.Application.Quizzes;

public record QuizSummaryDto(
    Guid Id,
    string Title,
    string Description,
    Guid AuthorId,
    string AuthorName,
    DateTime CreatedAt,
    int Questions,
    int MaxPoints,
    int Players,
    bool Started,
    int? MyPoints);          // null until the current user has finished

// Never says which option is right: the browser must not know before the answers are sent.
public record PlayOptionDto(Guid Id, string Text);
public record PlayQuestionDto(Guid Id, string Text, IReadOnlyList<PlayOptionDto> Options);
public record QuizPlayDto(DateTime StartedAt, IReadOnlyList<PlayQuestionDto> Questions);

public record ReviewOptionDto(Guid Id, string Text, bool IsCorrect, bool IsMine);
public record ReviewQuestionDto(string Text, IReadOnlyList<ReviewOptionDto> Options);

public record LeaderboardRowDto(int Rank, Guid UserId, string DisplayName, int Points, int Quizzes, int DurationSeconds);
public record LeaderboardDto(IReadOnlyList<LeaderboardRowDto> Top, LeaderboardRowDto? Me, int Players);

// Review is null until the current user has finished (the author always sees it).
public record QuizDetailsDto(
    QuizSummaryDto Quiz, LeaderboardDto Leaderboard, IReadOnlyList<ReviewQuestionDto>? Review);

public record NewOption(string Text, bool IsCorrect);
public record NewQuestion(string Text, IReadOnlyList<NewOption> Options);
public record CreateQuizCommand(string Title, string? Description, IReadOnlyList<NewQuestion> Questions);
public record QuizAnswerCommand(Guid QuestionId, Guid OptionId);

public interface IQuizService
{
    Task<IReadOnlyList<QuizSummaryDto>> GetQuizzesAsync(CancellationToken ct = default);
    Task<QuizDetailsDto> GetQuizAsync(Guid quizId, CancellationToken ct = default);
    Task<Guid> CreateAsync(CreateQuizCommand command, CancellationToken ct = default);
    Task DeleteAsync(Guid quizId, bool asAdmin, CancellationToken ct = default);

    // Starting again (after closing the page, for example) resumes the same attempt: the clock keeps running.
    Task<QuizPlayDto> StartAsync(Guid quizId, CancellationToken ct = default);
    Task SubmitAsync(Guid quizId, IReadOnlyList<QuizAnswerCommand> answers, CancellationToken ct = default);

    Task<LeaderboardDto> GetLeaderboardAsync(bool thisMonthOnly, CancellationToken ct = default);
}

public static class QuizRules
{
    public const int PointsPerQuestion = 10;
    public const int MaxTitleLength = 150;
    public const int MaxDescriptionLength = 500;
    public const int MaxQuestions = 20;
    public const int MaxQuestionLength = 300;
    public const int MinOptions = 2;
    public const int MaxOptions = 6;
    public const int MaxOptionLength = 200;

    // Returns a trimmed copy, or throws ArgumentException.
    public static CreateQuizCommand Validate(CreateQuizCommand command)
    {
        var title = Clean(command.Title, MaxTitleLength, "The title");
        var description = command.Description?.Trim() ?? "";
        if (description.Length > MaxDescriptionLength)
            throw new ArgumentException($"The description cannot exceed {MaxDescriptionLength} characters.");

        var questions = command.Questions ?? [];
        if (questions.Count is 0 or > MaxQuestions)
            throw new ArgumentException($"A quiz has 1 to {MaxQuestions} questions.");

        return new CreateQuizCommand(title, description, questions.Select((question, i) =>
        {
            var label = $"Question {i + 1}";
            var text = Clean(question?.Text, MaxQuestionLength, label);
            var options = (question!.Options ?? [])
                .Select(o => new NewOption(Clean(o?.Text, MaxOptionLength, $"{label}: each option"), o!.IsCorrect))
                .ToList();
            if (options.Count is < MinOptions or > MaxOptions)
                throw new ArgumentException($"{label} needs {MinOptions} to {MaxOptions} options.");
            if (options.Select(o => o.Text).Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Count)
                throw new ArgumentException($"{label} has the same option twice.");
            if (options.Count(o => o.IsCorrect) != 1)
                throw new ArgumentException($"{label} needs exactly one right answer.");
            return new NewQuestion(text, options);
        }).ToList());
    }

    private static string Clean(string? value, int maxLength, string label)
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0)
            throw new ArgumentException($"{label} needs a text.");
        if (text.Length > maxLength)
            throw new ArgumentException($"{label} cannot exceed {maxLength} characters.");
        return text;
    }
}

public static class Leaderboard
{
    public const int TopSize = 10;

    public record Score(Guid UserId, string DisplayName, int Points, int Quizzes, int DurationSeconds);

    // Most points first; with the same points, the fastest. A full tie shares the rank (1, 2, 2, 4).
    public static LeaderboardDto Build(IEnumerable<Score> scores, Guid currentUserId)
    {
        var sorted = scores
            .OrderByDescending(s => s.Points).ThenBy(s => s.DurationSeconds).ThenBy(s => s.DisplayName)
            .ToList();
        var rows = new List<LeaderboardRowDto>(sorted.Count);
        foreach (var s in sorted)
        {
            var tied = rows.Count > 0 && rows[^1].Points == s.Points && rows[^1].DurationSeconds == s.DurationSeconds;
            rows.Add(new LeaderboardRowDto(
                tied ? rows[^1].Rank : rows.Count + 1, s.UserId, s.DisplayName, s.Points, s.Quizzes, s.DurationSeconds));
        }
        return new LeaderboardDto(
            rows.Take(TopSize).ToList(), rows.FirstOrDefault(r => r.UserId == currentUserId), rows.Count);
    }
}
