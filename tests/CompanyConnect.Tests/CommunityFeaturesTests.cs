using CompanyConnect.Application.Media;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Recognition;
using CompanyConnect.Domain.Entities;
using CompanyConnect.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CompanyConnect.Tests;

public sealed class CommunityFeaturesTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly AppDbContext db;
    private readonly FakeClock clock = new();
    private readonly Recorder sent = new();
    private readonly User ann = new() { DisplayName = "Ann", Email = "ann@company.com", Department = "IT" };
    private readonly User bob = new() { DisplayName = "Bob", Email = "bob@company.com", Department = "IT" };
    private readonly Post feedPost;
    private readonly Post privatePost;

    public CommunityFeaturesTests()
    {
        connection.Open();
        db = new SqliteAppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        ann.CreatedAt = bob.CreatedAt = clock.Now.UtcDateTime.AddDays(-60);
        var board = new Group { Name = "Board", OwnerId = ann.Id };
        feedPost = new Post { AuthorId = ann.Id, Content = "Lunch?", CreatedAt = clock.Now.UtcDateTime.AddHours(-2) };
        privatePost = new Post { AuthorId = ann.Id, GroupId = board.Id, Content = "Secret", CreatedAt = clock.Now.UtcDateTime.AddHours(-1) };
        db.DomainUsers.AddRange(ann, bob);
        db.Groups.Add(board);
        db.GroupMembers.Add(new GroupMember { GroupId = board.Id, UserId = ann.Id });
        db.Posts.AddRange(feedPost, privatePost);
        db.SaveChanges();
    }

    // ---- Kudos ----

    [Fact]
    public async Task Kudos_AreSentAndNotified()
    {
        await Kudos(ann).SendAsync(bob.Id, KudosBadge.TeamPlayer, " Thanks! ");

        var item = Assert.Single((await Kudos(bob).GetWallAsync(bob.Id, 1, 10)).Items);
        Assert.Equal(("Thanks!", "Ann", "Bob"), (item.Message, item.SenderName, item.RecipientName));
        Assert.Equal(1, (await Kudos(ann).GetSummaryAsync(bob.Id)).Total);
        Assert.Equal(bob.Id, Assert.Single(sent.UserIds));
    }

    [Fact]
    public async Task Kudos_RejectSelfEmptyAndTooMany()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Kudos(ann).SendAsync(ann.Id, KudosBadge.GoodVibes, "Me!"));
        await Assert.ThrowsAsync<ArgumentException>(() => Kudos(ann).SendAsync(bob.Id, KudosBadge.GoodVibes, " "));

        for (var i = 0; i < KudosRules.MaxPerDay; i++)
            await Kudos(ann).SendAsync(bob.Id, KudosBadge.GoodVibes, "Thanks");
        await Assert.ThrowsAsync<ArgumentException>(() => Kudos(ann).SendAsync(bob.Id, KudosBadge.GoodVibes, "Thanks"));

        clock.Now = clock.Now.AddDays(1).AddMinutes(1);
        await Kudos(ann).SendAsync(bob.Id, KudosBadge.GoodVibes, "Thanks");
    }

    [Fact]
    public async Task DeactivatedPeople_ReceiveNoKudos_AndLeaveTheFigures()
    {
        db.Users.Add(new ApplicationUser
        {
            Id = bob.Id, UserName = bob.Email, Email = bob.Email, DisplayName = "Bob",
            LockoutEnabled = true, LockoutEnd = DateTimeOffset.MaxValue
        });
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<ArgumentException>(() => Kudos(ann).SendAsync(bob.Id, KudosBadge.GoodVibes, "Thanks"));
        var figures = await Analytics();
        Assert.Equal((0, 1), (figures.InactiveUsers, figures.Departments.Single().Users));
    }

    [Fact]
    public async Task DeletingAGroup_RemovesTheNotificationsAboutItsPosts()
    {
        db.Notifications.AddRange(
            new Notification { UserId = ann.Id, Message = "Group post", Link = PostLinks.For(privatePost.Id) },
            new Notification { UserId = ann.Id, Message = "Feed post", Link = PostLinks.For(feedPost.Id) });
        await db.SaveChangesAsync();

        await new CommunityService(db, new CurrentUser(ann)).DeleteGroupAsync(privatePost.GroupId!.Value);

        Assert.Equal("Feed post", (await db.Notifications.SingleAsync()).Message);
    }

    // ---- Polls ----

    [Theory]
    [InlineData("Only one")]
    [InlineData("Same", "same ")]
    [InlineData("1", "2", "3", "4", "5", "6", "7")]
    public void InvalidPolls_AreRejected(params string[] options)
        => Assert.Throws<ArgumentException>(() => PollRules.Parse(options, 7));

    [Fact]
    public void APost_WithoutOptions_HasNoPoll() => Assert.Null(PollRules.Parse([" ", ""], null));

    [Fact]
    public async Task PollResults_AreHiddenUntilTheVote_AndAVoteCanChange()
    {
        var options = await NewPollAsync(feedPost);
        var before = await PollOf(bob, feedPost);
        Assert.All(before.Options, o => Assert.Null(o.Votes));

        await Tools(bob).VoteAsync(feedPost.Id, options[0]);
        var after = await Tools(bob).VoteAsync(feedPost.Id, options[1]);

        Assert.Equal((1, options[1]), (after.TotalVotes, after.MyVote!.Value));
        Assert.Equal([0, 1], after.Options.Select(o => o.Votes!.Value));
        Assert.Equal(1, (await PollOf(ann, feedPost)).Options[1].Votes);   // the author sees the results
    }

    [Fact]
    public async Task Votes_AreRefused_OnClosedPollsForeignOptionsAndPrivatePosts()
    {
        var options = await NewPollAsync(feedPost);
        var secret = await NewPollAsync(privatePost);
        await Assert.ThrowsAsync<ArgumentException>(() => Tools(bob).VoteAsync(feedPost.Id, secret[0]));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Tools(bob).VoteAsync(privatePost.Id, secret[0]));

        clock.Now = clock.Now.AddDays(8);
        await Assert.ThrowsAsync<ArgumentException>(() => Tools(bob).VoteAsync(feedPost.Id, options[0]));
    }

    [Fact]
    public async Task DeletingAPost_DeletesItsPollVotesAndBookmarks()
    {
        var options = await NewPollAsync(feedPost);
        await Tools(bob).VoteAsync(feedPost.Id, options[0]);
        await Tools(bob).SetSavedAsync(feedPost.Id, true);
        var user = new CurrentUser(ann);

        await new ModerationService(db, user, sent, new MentionService(db, user, sent)).DeletePostAsync(feedPost.Id);

        Assert.Equal(0, await db.PostPolls.CountAsync() + await db.PollOptions.CountAsync()
            + await db.PollVotes.CountAsync() + await db.SavedPosts.CountAsync());
    }

    // ---- Bookmarks and announcements ----

    [Fact]
    public async Task SavedPosts_ArePrivate_AndFollowTheVisibilityRules()
    {
        await Tools(bob).SetSavedAsync(feedPost.Id, true);
        await Tools(bob).SetSavedAsync(feedPost.Id, true);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Tools(bob).SetSavedAsync(privatePost.Id, true));

        Assert.Equal(1, (await Tools(bob).GetSavedAsync(1, 10)).Total);
        Assert.Equal(0, (await Tools(ann).GetSavedAsync(1, 10)).Total);

        await Tools(bob).SetSavedAsync(feedPost.Id, false);
        Assert.Equal(0, (await Tools(bob).GetSavedAsync(1, 10)).Total);
    }

    [Fact]
    public async Task Announcements_LeaveTheFeed_AndCannotComeFromAGroup()
    {
        await Tools(ann).SetPinnedAsync(feedPost.Id, true);

        Assert.Equal(feedPost.Id, Assert.Single(await Tools(bob).GetPinnedAsync()).Id);
        Assert.Empty(await new PostRepository(db).GetFeedAsync(1, 10));
        await Assert.ThrowsAsync<ArgumentException>(() => Tools(ann).SetPinnedAsync(privatePost.Id, true));
    }

    [Fact]
    public async Task CommentsOfPrivatePosts_AreNotReturnedToOutsiders()
    {
        db.Comments.AddRange(
            new Comment { PostId = feedPost.Id, AuthorId = ann.Id, Content = "Yes" },
            new Comment { PostId = privatePost.Id, AuthorId = ann.Id, Content = "Secret" });
        await db.SaveChangesAsync();

        Assert.Equal("Yes", Assert.Single(await Tools(bob).GetCommentsAsync([feedPost.Id, privatePost.Id])).Content);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Tools(bob).GetPostAsync(privatePost.Id));
    }

    // ---- Analytics ----

    [Fact]
    public async Task Analytics_CountContributorsAnswersAndInactivePeople()
    {
        db.Comments.Add(new Comment
        {
            PostId = feedPost.Id,
            AuthorId = ann.Id,   // her own comment is not an answer
            Content = "Anyone?",
            CreatedAt = feedPost.CreatedAt.AddMinutes(5)
        });
        await db.SaveChangesAsync();
        var quiet = await Analytics();
        Assert.Equal((2, 2, 1, 1), (quiet.Posts, quiet.UnansweredPosts, quiet.Contributors, quiet.InactiveUsers));
        Assert.Null(quiet.MedianFirstResponseMinutes);

        db.Reactions.Add(new Reaction { PostId = feedPost.Id, UserId = bob.Id, CreatedAt = feedPost.CreatedAt.AddMinutes(30) });
        await db.SaveChangesAsync();
        var lively = await Analytics();
        Assert.Equal((1, 2, 0, 30), (lively.UnansweredPosts, lively.Contributors, lively.InactiveUsers, lively.MedianFirstResponseMinutes));
        Assert.Equal((2, 2), (lively.Departments.Single().Users, lively.Departments.Single().ActiveUsers));
        Assert.Equal(4, lively.Heatmap.Sum(row => row.Sum()));
    }

    [Fact]
    public async Task Cohorts_ShowWhoCameBack_AndLeaveFutureWeeksEmpty()
    {
        var monday = EngagementAnalyticsService.Monday(clock.Now.UtcDateTime);
        ann.CreatedAt = monday.AddDays(-14);
        bob.CreatedAt = monday.AddDays(-13);
        db.ActivityEvents.AddRange(
            new ActivityEvent { UserId = ann.Id, CreatedAt = monday.AddDays(-14) },
            new ActivityEvent { UserId = bob.Id, CreatedAt = monday.AddDays(-13) },
            new ActivityEvent { UserId = bob.Id, CreatedAt = monday.AddDays(-6) });
        await db.SaveChangesAsync();

        var cohort = (await Analytics()).Cohorts.Single(c => c.Size > 0);

        Assert.Equal(2, cohort.Size);
        Assert.Equal([2, 1, 1, null, null, null], cohort.Retained);   // Ann posted this week
    }

    private async Task<List<Guid>> NewPollAsync(Post post)
    {
        await Tools(ann).AddPollAsync(post.Id, new NewPoll(["Pizza", "Salad"], 7));
        return await db.PollOptions.Where(o => o.PostId == post.Id).OrderBy(o => o.Position).Select(o => o.Id).ToListAsync();
    }

    private async Task<PollDto> PollOf(User user, Post post)
        => (await new PostExtrasService(db, new CurrentUser(user), sent, new MemoryPhotoStore(), new MediaLinks("test", TimeProvider.System)).GetExtrasAsync([post.Id])).Single().Poll!;

    private Task<Application.Admin.AdminEngagementDto> Analytics() => new EngagementAnalyticsService(db, clock).GetAsync(7);
    private KudosService Kudos(User user) => new(db, new CurrentUser(user), sent, clock);
    private PostToolsService Tools(User user) => new(db, new CurrentUser(user), clock);

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    private sealed class FakeClock : TimeProvider
    {
        // Close to the real time: the extras of a post use the system clock. Thursday noon, for stable weeks.
        public DateTimeOffset Now { get; set; } = new(
            EngagementAnalyticsService.Monday(DateTime.UtcNow).AddDays(3).AddHours(12), TimeSpan.Zero);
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

    private sealed class Recorder : INotificationService
    {
        public List<Guid> UserIds { get; } = [];

        public Task NotifyAsync(Guid userId, NotificationType type, string message,
            string? link = null, CancellationToken ct = default)
        {
            UserIds.Add(userId);
            return Task.CompletedTask;
        }
    }
}
