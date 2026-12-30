using CompanyConnect.Domain.Entities;
using CompanyConnect.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Tests;

public sealed class DemoDataTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 30, 9, 0, 0, DateTimeKind.Utc);
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly User ann = new() { DisplayName = "Ann", Email = "ann@company.com" };

    public DemoDataTests()
    {
        connection.Open();
        using var db = Open();
        db.Database.EnsureCreated();
        db.DomainUsers.Add(ann);
        db.Posts.Add(new Post { AuthorId = ann.Id, Content = "My own post" });
        db.Groups.Add(new Group { OwnerId = ann.Id, Name = "Tech Corner", IsPublic = true });
        db.SaveChanges();
    }

    [Fact]
    public async Task Seeding_FillsTheSite_AndCanBeRepeated()
    {
        DemoSummary first, second;
        await using (var db = Open()) first = await new DemoData(db, Now).SeedAsync("local-only");
        await using (var db = Open()) second = await new DemoData(db, Now).SeedAsync("local-only");

        Assert.Equal(first, second);
        await using var check = Open();
        Assert.Equal(first.Posts + 1, await check.Posts.CountAsync());
        Assert.Equal(first.Groups + 1, await check.Groups.CountAsync());
        Assert.Equal(first.Posts, await check.VisiblePosts(ann.Id).CountAsync());
        Assert.False(await check.Comments.AnyAsync(c => c.CreatedAt > Now));
        Assert.False(await check.Reactions.AnyAsync(r => r.CreatedAt > Now));

        var events = await check.SocialEvents.ToListAsync();
        Assert.Equal(DayOfWeek.Friday, events.Single(e => e.Title == "Friday tournament").StartsAt.DayOfWeek);
        Assert.Equal(DayOfWeek.Sunday, events.Single(e => e.Title == "Sunday football").StartsAt.DayOfWeek);

        var account = await check.Users.FirstAsync();
        Assert.Equal(PasswordVerificationResult.Success,
            new PasswordHasher<ApplicationUser>().VerifyHashedPassword(account, account.PasswordHash!, "local-only"));
    }

    [Fact]
    public async Task WithoutAPassword_NobodyCanSignIn()
    {
        await using var db = Open();
        await new DemoData(db, Now).SeedAsync();
        Assert.All(await db.Users.ToListAsync(), u => Assert.Null(u.PasswordHash));
        await Assert.ThrowsAsync<ArgumentException>(() => new DemoData(db, Now).SeedAsync("short"));
    }

    [Fact]
    public async Task Removing_KeepsWhatTheUserCreated()
    {
        await using (var db = Open()) await new DemoData(db, Now).SeedAsync();
        await using (var db = Open())
        {
            var post = await db.Posts.FirstAsync(p => p.AuthorId != ann.Id);
            db.Comments.Add(new Comment { PostId = post.Id, AuthorId = ann.Id, Content = "Nice" });
            db.Reactions.Add(new Reaction { PostId = post.Id, UserId = ann.Id });
            await db.SaveChangesAsync();
        }
        await using (var db = Open()) await new DemoData(db, Now).RemoveAsync();

        await using var check = Open();
        Assert.Equal("My own post", (await check.Posts.SingleAsync()).Content);
        Assert.Equal("Tech Corner", (await check.Groups.SingleAsync()).Name);
        Assert.Equal(2, await check.DomainUsers.CountAsync());
        Assert.Empty(await check.Users.ToListAsync());
        Assert.Equal(0, await check.Comments.CountAsync() + await check.Reactions.CountAsync()
            + await check.GroupMembers.CountAsync() + await check.GroupInvitations.CountAsync()
            + await check.Kudos.CountAsync() + await check.Conversations.CountAsync() + await check.ChatMessages.CountAsync()
            + await check.SocialEvents.CountAsync() + await check.Quizzes.CountAsync() + await check.QuizAnswers.CountAsync()
            + await check.PostTags.CountAsync() + await check.PollVotes.CountAsync() + await check.ActivityEvents.CountAsync());
    }

    public void Dispose() => connection.Dispose();

    private AppDbContext Open()
        => new SqliteAppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
}
