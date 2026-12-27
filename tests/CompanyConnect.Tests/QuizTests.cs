using System.Text.Json;
using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Quizzes;
using CompanyConnect.Domain.Entities;
using CompanyConnect.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CompanyConnect.Tests;

public sealed class QuizTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly AppDbContext db;
    private readonly FakeClock clock = new();
    private readonly User ann = new() { DisplayName = "Ann", Email = "ann@company.com" };
    private readonly User bob = new() { DisplayName = "Bob", Email = "bob@company.com" };
    private readonly User cat = new() { DisplayName = "Cat", Email = "cat@company.com" };

    public QuizTests()
    {
        connection.Open();
        db = new SqliteAppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.DomainUsers.AddRange(ann, bob, cat);
        db.SaveChanges();
    }

    [Fact]
    public void InvalidQuizzes_AreRejected()
    {
        var good = new NewQuestion("2 + 2?", [new("4", true), new("5", false)]);
        CreateQuizCommand[] invalid =
        [
            new(" ", "", [good]),
            new("No question", "", []),
            new("Too many", "", Enumerable.Repeat(good, QuizRules.MaxQuestions + 1).ToList()),
            new("One option", "", [good with { Options = [new("4", true)] }]),
            new("No right answer", "", [good with { Options = [new("4", false), new("5", false)] }]),
            new("Two right answers", "", [good with { Options = [new("4", true), new("5", true)] }]),
            new("Same option", "", [good with { Options = [new("A", true), new("a ", false)] }])
        ];

        Assert.All(invalid, command => Assert.Throws<ArgumentException>(() => QuizRules.Validate(command)));
    }

    [Fact]
    public async Task Questions_NeverRevealTheRightAnswer_BeforeTheEnd()
    {
        var id = await NewQuizAsync();

        Assert.DoesNotContain("correct", JsonSerializer.Serialize(await Quizzes(bob).StartAsync(id)), StringComparison.OrdinalIgnoreCase);
        Assert.Null((await Quizzes(bob).GetQuizAsync(id)).Review);

        await PlayAsync(bob, id, right: 1, seconds: 10);
        var review = (await Quizzes(bob).GetQuizAsync(id)).Review!;
        Assert.Equal([true, false], review.Select(q => q.Options.Single(o => o.IsMine).IsCorrect));
    }

    [Fact]
    public async Task AQuiz_CountsOnlyOnce()
    {
        var id = await NewQuizAsync();
        await PlayAsync(bob, id, right: 1, seconds: 10);

        await Assert.ThrowsAsync<ArgumentException>(() => Quizzes(bob).StartAsync(id));
        await Assert.ThrowsAsync<ArgumentException>(() => Quizzes(bob).SubmitAsync(id, []));
        Assert.Equal(10, (await Quizzes(bob).GetQuizAsync(id)).Quiz.MyPoints);
    }

    [Fact]
    public async Task Resuming_DoesNotResetTheClock()
    {
        var id = await NewQuizAsync();
        await Quizzes(bob).StartAsync(id);
        clock.Now = clock.Now.AddSeconds(60);
        await PlayAsync(bob, id, right: 2, seconds: 5);

        Assert.Equal(65, (await Quizzes(bob).GetLeaderboardAsync(false)).Me!.DurationSeconds);
    }

    [Fact]
    public async Task TheAuthor_CannotPlay_ButSeesTheAnswers()
    {
        var id = await NewQuizAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => Quizzes(ann).StartAsync(id));
        Assert.NotNull((await Quizzes(ann).GetQuizAsync(id)).Review);
    }

    [Fact]
    public async Task IncompleteOrForeignAnswers_AreRejected()
    {
        var id = await NewQuizAsync();
        var other = await Quizzes(cat).StartAsync(await NewQuizAsync());
        var play = await Quizzes(bob).StartAsync(id);
        var first = play.Questions[0];
        QuizAnswerCommand valid = new(first.Id, first.Options[0].Id);

        await Assert.ThrowsAsync<ArgumentException>(() => Quizzes(bob).SubmitAsync(id, [valid]));
        await Assert.ThrowsAsync<ArgumentException>(() => Quizzes(bob).SubmitAsync(id, [valid, valid]));
        await Assert.ThrowsAsync<ArgumentException>(() => Quizzes(bob).SubmitAsync(id,
            [valid, new(other.Questions[0].Id, other.Questions[0].Options[0].Id)]));
        Assert.Null((await Quizzes(bob).GetQuizAsync(id)).Quiz.MyPoints);
    }

    [Fact]
    public async Task Leaderboard_AddsPoints_ThenPrefersTheFastest()
    {
        var one = await NewQuizAsync();
        var two = await NewQuizAsync();
        await PlayAsync(bob, one, right: 2, seconds: 50);
        await PlayAsync(cat, one, right: 2, seconds: 20);
        Assert.Equal(["Cat", "Bob"], (await Quizzes(ann).GetLeaderboardAsync(true)).Top.Select(r => r.DisplayName));

        await PlayAsync(bob, two, right: 1, seconds: 50);
        var board = await Quizzes(cat).GetLeaderboardAsync(true);
        Assert.Equal([("Bob", 30, 2), ("Cat", 20, 1)], board.Top.Select(r => (r.DisplayName, r.Points, r.Quizzes)));
        Assert.Equal(2, board.Me!.Rank);
    }

    [Fact]
    public async Task MonthlyLeaderboard_StartsAgainEachMonth()
    {
        await PlayAsync(bob, await NewQuizAsync(), right: 2, seconds: 5);
        clock.Now = clock.Now.AddMonths(1);

        Assert.Empty((await Quizzes(bob).GetLeaderboardAsync(true)).Top);
        Assert.Single((await Quizzes(bob).GetLeaderboardAsync(false)).Top);
    }

    [Fact]
    public void Ties_ShareARank_AndTheCurrentUserIsAlwaysReturned()
    {
        var me = Guid.NewGuid();
        var scores = Enumerable.Range(0, 12)
            .Select(i => new Leaderboard.Score(Guid.NewGuid(), $"P{i:00}", 100 - i / 2 * 10, 1, 30))
            .Append(new Leaderboard.Score(me, "Me", 0, 1, 30));

        var board = Leaderboard.Build(scores, me);

        Assert.Equal([1, 1, 3, 3], board.Top.Take(4).Select(r => r.Rank));
        Assert.Equal(Leaderboard.TopSize, board.Top.Count);
        Assert.Equal((13, 13), (board.Me!.Rank, board.Players));
    }

    [Fact]
    public async Task Deleting_RemovesThePoints_AndIsReservedToTheAuthorOrAnAdministrator()
    {
        var id = await NewQuizAsync();
        await PlayAsync(bob, id, right: 2, seconds: 5);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Quizzes(bob).DeleteAsync(id, asAdmin: false));
        await Quizzes(ann).DeleteAsync(id, asAdmin: false);

        Assert.Empty((await Quizzes(bob).GetLeaderboardAsync(false)).Top);
        Assert.Equal(0, await db.QuizOptions.CountAsync() + await db.QuizAnswers.CountAsync());
    }

    private Task<Guid> NewQuizAsync() => Quizzes(ann).CreateAsync(new CreateQuizCommand("Maths", "",
    [
        new("2 + 2?", [new("4", true), new("5", false)]),
        new("3 + 3?", [new("7", false), new("6", true)])
    ]));

    private async Task PlayAsync(User user, Guid quizId, int right, int seconds)
    {
        var play = await Quizzes(user).StartAsync(quizId);
        clock.Now = clock.Now.AddSeconds(seconds);
        var correct = await db.QuizOptions.Where(o => o.IsCorrect).Select(o => o.Id).ToListAsync();
        await Quizzes(user).SubmitAsync(quizId, play.Questions
            .Select((q, i) => new QuizAnswerCommand(q.Id, q.Options.First(o => correct.Contains(o.Id) == i < right).Id))
            .ToList());
    }

    private QuizService Quizzes(User user) => new(db, new CurrentUser(user), clock);

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 6, 1, 8, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class CurrentUser(User user) : ICurrentUser
    {
        public Guid UserId => user.Id;
        public string DisplayName => user.DisplayName;
    }

    // SQLite cannot compare DateTimeOffset values, which the filter on deactivated accounts does.
    private sealed class SqliteAppDbContext(DbContextOptions<AppDbContext> options) : AppDbContext(options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder builder)
            => builder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }
}
