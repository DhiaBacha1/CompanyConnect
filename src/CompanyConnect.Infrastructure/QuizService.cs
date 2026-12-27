using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Quizzes;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class QuizService(AppDbContext db, ICurrentUser currentUser, TimeProvider clock) : IQuizService
{
    private const int MaxQuizzes = 100;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // =====================================================================
    //  Reading
    // =====================================================================

    public async Task<IReadOnlyList<QuizSummaryDto>> GetQuizzesAsync(CancellationToken ct = default)
        => await Project(db.Quizzes.OrderByDescending(q => q.CreatedAt).Take(MaxQuizzes)).ToListAsync(ct);

    public async Task<QuizDetailsDto> GetQuizAsync(Guid quizId, CancellationToken ct = default)
    {
        var quiz = await Project(db.Quizzes.Where(q => q.Id == quizId)).FirstOrDefaultAsync(ct) ?? throw NotFound();
        var mayReview = quiz.MyPoints is not null || quiz.AuthorId == currentUser.UserId;
        return new QuizDetailsDto(
            quiz,
            await RankAsync(db.QuizAttempts.Where(a => a.QuizId == quizId), ct),
            mayReview ? await GetReviewAsync(quizId, ct) : null);
    }

    public Task<LeaderboardDto> GetLeaderboardAsync(bool thisMonthOnly, CancellationToken ct = default)
    {
        var attempts = db.QuizAttempts.AsQueryable();
        if (thisMonthOnly)
        {
            var firstDay = new DateTime(Now.Year, Now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            attempts = attempts.Where(a => a.FinishedAt >= firstDay);
        }
        return RankAsync(attempts, ct);
    }

    // =====================================================================
    //  Writing a quiz
    // =====================================================================

    public async Task<Guid> CreateAsync(CreateQuizCommand command, CancellationToken ct = default)
    {
        var clean = QuizRules.Validate(command);
        var quiz = new Quiz
        {
            AuthorId = currentUser.UserId,
            Title = clean.Title,
            Description = clean.Description!,
            CreatedAt = Now
        };
        db.Quizzes.Add(quiz);

        for (var i = 0; i < clean.Questions.Count; i++)
        {
            var question = new QuizQuestion { QuizId = quiz.Id, Position = i, Text = clean.Questions[i].Text };
            db.QuizQuestions.Add(question);
            db.QuizOptions.AddRange(clean.Questions[i].Options.Select((o, position) => new QuizOption
            {
                QuestionId = question.Id,
                Position = position,
                Text = o.Text,
                IsCorrect = o.IsCorrect
            }));
        }
        await db.SaveChangesAsync(ct);
        return quiz.Id;
    }

    // Also removes the points that people earned with it.
    public async Task DeleteAsync(Guid quizId, bool asAdmin, CancellationToken ct = default)
    {
        var authorId = await GetAuthorIdAsync(quizId, ct);
        if (!asAdmin && authorId != currentUser.UserId)
            throw new UnauthorizedAccessException("Only the author can delete this quiz.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.QuizAttempts.Where(a => a.QuizId == quizId).ExecuteDeleteAsync(ct);   // and their answers
        await db.Quizzes.Where(q => q.Id == quizId).ExecuteDeleteAsync(ct);            // and its questions
        await transaction.CommitAsync(ct);
    }

    // =====================================================================
    //  Playing
    // =====================================================================

    public async Task<QuizPlayDto> StartAsync(Guid quizId, CancellationToken ct = default)
    {
        if (await GetAuthorIdAsync(quizId, ct) == currentUser.UserId)
            throw new ArgumentException("You wrote this quiz, so you cannot play it.");

        var attempt = await FindAttemptAsync(quizId, ct);
        if (attempt is null)
        {
            var added = new QuizAttempt { QuizId = quizId, UserId = currentUser.UserId, StartedAt = Now };
            db.QuizAttempts.Add(added);
            try
            {
                await db.SaveChangesAsync(ct);
                attempt = added;
            }
            catch (DbUpdateException)
            {
                // Double click, or two tabs: the other request created the attempt.
                db.Entry(added).State = EntityState.Detached;
                attempt = await FindAttemptAsync(quizId, ct);
                if (attempt is null) throw;
            }
        }
        if (attempt.FinishedAt is not null)
            throw AlreadyPlayed();

        var (questions, options) = await LoadQuestionsAsync(quizId, ct);
        return new QuizPlayDto(attempt.StartedAt, questions
            .Select(q => new PlayQuestionDto(q.Id, q.Text,
                options[q.Id].Select(o => new PlayOptionDto(o.Id, o.Text)).ToList()))
            .ToList());
    }

    public async Task SubmitAsync(
        Guid quizId, IReadOnlyList<QuizAnswerCommand> answers, CancellationToken ct = default)
    {
        await GetAuthorIdAsync(quizId, ct);
        var attempt = await FindAttemptAsync(quizId, ct)
            ?? throw new ArgumentException("Start the quiz before sending your answers.");
        if (attempt.FinishedAt is not null)
            throw AlreadyPlayed();

        var (questions, options) = await LoadQuestionsAsync(quizId, ct);
        var chosen = new List<QuizOption>();
        foreach (var answer in answers)
        {
            var option = options[answer.QuestionId].FirstOrDefault(o => o.Id == answer.OptionId)
                ?? throw new ArgumentException("This answer does not belong to the quiz.");
            if (chosen.Any(c => c.QuestionId == option.QuestionId))
                throw new ArgumentException("Each question accepts one answer.");
            chosen.Add(option);
        }
        if (chosen.Count != questions.Count)
            throw new ArgumentException("Please answer every question.");

        var now = Now;
        var points = chosen.Count(o => o.IsCorrect) * QuizRules.PointsPerQuestion;
        var seconds = (int)Math.Clamp((now - attempt.StartedAt).TotalSeconds, 0, int.MaxValue);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // The condition makes sure that two simultaneous submissions cannot both count.
        var updated = await db.QuizAttempts
            .Where(a => a.Id == attempt.Id && a.FinishedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.FinishedAt, (DateTime?)now)
                .SetProperty(a => a.DurationSeconds, seconds)
                .SetProperty(a => a.Points, points), ct);
        if (updated == 0)
            throw AlreadyPlayed();
        db.QuizAnswers.AddRange(chosen.Select(o => new QuizAnswer
        {
            AttemptId = attempt.Id,
            QuestionId = o.QuestionId,
            OptionId = o.Id
        }));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    // =====================================================================
    //  Helpers
    // =====================================================================

    private IQueryable<QuizSummaryDto> Project(IQueryable<Quiz> quizzes)
    {
        var userId = currentUser.UserId;
        return quizzes.AsNoTracking().Select(q => new QuizSummaryDto(
            q.Id,
            q.Title,
            q.Description,
            q.AuthorId,
            q.Author!.DisplayName,
            q.CreatedAt,
            db.QuizQuestions.Count(x => x.QuizId == q.Id),
            db.QuizQuestions.Count(x => x.QuizId == q.Id) * QuizRules.PointsPerQuestion,
            db.QuizAttempts.Count(a => a.QuizId == q.Id && a.FinishedAt != null),
            db.QuizAttempts.Any(a => a.QuizId == q.Id && a.UserId == userId),
            db.QuizAttempts.Where(a => a.QuizId == q.Id && a.UserId == userId && a.FinishedAt != null)
                .Select(a => (int?)a.Points).FirstOrDefault()));
    }

    private async Task<LeaderboardDto> RankAsync(IQueryable<QuizAttempt> attempts, CancellationToken ct)
    {
        // Deactivated accounts leave the leaderboard, as they leave the directory.
        var now = clock.GetUtcNow();
        var deactivated = db.Users.Where(u => u.LockoutEnabled && u.LockoutEnd > now).Select(u => u.Id);

        var totals = await attempts
            .Where(a => a.FinishedAt != null && !deactivated.Contains(a.UserId))
            .GroupBy(a => a.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                Points = g.Sum(a => a.Points),
                Quizzes = g.Count(),
                Seconds = g.Sum(a => a.DurationSeconds)
            })
            .Join(db.DomainUsers, t => t.UserId, u => u.Id,
                (t, u) => new { t.UserId, u.DisplayName, t.Points, t.Quizzes, t.Seconds })
            .ToListAsync(ct);

        return Leaderboard.Build(
            totals.Select(t => new Leaderboard.Score(t.UserId, t.DisplayName, t.Points, t.Quizzes, t.Seconds)),
            currentUser.UserId);
    }

    private async Task<IReadOnlyList<ReviewQuestionDto>> GetReviewAsync(Guid quizId, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var mine = (await db.QuizAnswers
                .Where(a => a.Attempt!.QuizId == quizId && a.Attempt.UserId == userId)
                .Select(a => a.OptionId)
                .ToListAsync(ct))
            .ToHashSet();
        var (questions, options) = await LoadQuestionsAsync(quizId, ct);
        return questions
            .Select(q => new ReviewQuestionDto(q.Text, options[q.Id]
                .Select(o => new ReviewOptionDto(o.Id, o.Text, o.IsCorrect, mine.Contains(o.Id)))
                .ToList()))
            .ToList();
    }

    private async Task<(List<QuizQuestion> Questions, ILookup<Guid, QuizOption> Options)> LoadQuestionsAsync(
        Guid quizId, CancellationToken ct)
    {
        var questions = await db.QuizQuestions.AsNoTracking()
            .Where(q => q.QuizId == quizId).OrderBy(q => q.Position).ToListAsync(ct);
        var options = await db.QuizOptions.AsNoTracking()
            .Where(o => o.Question!.QuizId == quizId).OrderBy(o => o.Position).ToListAsync(ct);
        return (questions, options.ToLookup(o => o.QuestionId));
    }

    private Task<QuizAttempt?> FindAttemptAsync(Guid quizId, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        return db.QuizAttempts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.QuizId == quizId && a.UserId == userId, ct);
    }

    private async Task<Guid> GetAuthorIdAsync(Guid quizId, CancellationToken ct)
        => await db.Quizzes.Where(q => q.Id == quizId).Select(q => (Guid?)q.AuthorId).FirstOrDefaultAsync(ct)
            ?? throw NotFound();

    private static KeyNotFoundException NotFound() => new("Quiz not found.");
    private static ArgumentException AlreadyPlayed() => new("You have already played this quiz.");
}
