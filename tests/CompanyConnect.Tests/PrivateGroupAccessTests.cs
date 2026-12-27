using CompanyConnect.Application.Media;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using CompanyConnect.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Tests;

// Runs the real queries on an in-memory SQLite database: knowing the id of a post
// in a private group must not be enough to read it or interact with it.
public sealed class PrivateGroupAccessTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly AppDbContext db;
    private readonly User member = new() { DisplayName = "Member", Email = "member@company.com" };
    private readonly User outsider = new() { DisplayName = "Outsider", Email = "outsider@company.com" };
    private readonly Post privatePost;
    private readonly Post publicPost;
    private readonly Post feedPost;
    private readonly Comment privateComment;

    public PrivateGroupAccessTests()
    {
        connection.Open();
        db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();

        var privateGroup = new Group { Name = "Private", OwnerId = member.Id };
        var publicGroup = new Group { Name = "Public", OwnerId = member.Id, IsPublic = true };
        privatePost = new Post { AuthorId = member.Id, GroupId = privateGroup.Id, Content = "Secret" };
        publicPost = new Post { AuthorId = member.Id, GroupId = publicGroup.Id, Content = "Open" };
        feedPost = new Post { AuthorId = member.Id, Content = "Hello" };
        privateComment = new Comment { PostId = privatePost.Id, AuthorId = member.Id, Content = "Secret comment" };

        db.DomainUsers.AddRange(member, outsider);
        db.Groups.AddRange(privateGroup, publicGroup);
        db.GroupMembers.Add(new GroupMember { GroupId = privateGroup.Id, UserId = member.Id });
        db.Posts.AddRange(privatePost, publicPost, feedPost);
        db.Comments.Add(privateComment);
        db.Reactions.Add(new Reaction { PostId = privatePost.Id, UserId = member.Id });
        db.SaveChanges();
    }

    [Fact]
    public async Task Outsider_SeesOnlyFeedAndPublicGroupPosts()
    {
        var visible = await db.VisiblePosts(outsider.Id).Select(p => p.Id).ToListAsync();

        Assert.Equal(new[] { publicPost.Id, feedPost.Id }.Order(), visible.Order());
    }

    [Fact]
    public async Task HiddenPost_IsVisibleToNobody()
    {
        feedPost.IsHidden = true;
        await db.SaveChangesAsync();

        Assert.False(await db.VisiblePosts(member.Id).AnyAsync(p => p.Id == feedPost.Id));
    }

    [Fact]
    public async Task Comments_AreReadableByMembersOnly()
    {
        Assert.Single(await Comments(member).GetByPostAsync(privatePost.Id));
        Assert.Empty(await Comments(outsider).GetByPostAsync(privatePost.Id));
    }

    [Fact]
    public async Task Outsider_CannotComment()
        => await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            new CreateCommentHandler(Comments(outsider), new CurrentUser(outsider), new NoNotifications())
                .HandleAsync(new CreateCommentCommand(privatePost.Id, "Hi")));

    [Fact]
    public async Task Outsider_CannotReact()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            new ReactionRepository(db).ToggleAsync(privatePost.Id, outsider.Id, "Like"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            Extras(outsider).SetReactionAsync(privatePost.Id, "Love"));
    }

    [Fact]
    public async Task Extras_AreEmptyForOutsiders()
    {
        Assert.NotEmpty((await Extras(member).GetExtrasAsync([privatePost.Id])).Single().Reactions);
        Assert.Empty((await Extras(outsider).GetExtrasAsync([privatePost.Id])).Single().Reactions);
    }

    [Theory]
    [InlineData("Post")]
    [InlineData("Comment")]
    public async Task Outsider_CannotReport(string type)
    {
        var user = new CurrentUser(outsider);
        var mentions = new MentionService(db, user, new NoNotifications());
        var moderation = new ModerationService(db, user, new NoNotifications(), mentions);
        var id = type == "Post" ? privatePost.Id : privateComment.Id;

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            moderation.ReportAsync(type, id, nameof(ReportReason.Other), "Test"));
    }

    [Fact]
    public async Task Notifications_LinkToThePost()
    {
        var sent = new RecordingNotifications();
        var user = new CurrentUser(outsider);
        await new CreateCommentHandler(Comments(outsider), user, sent)
            .HandleAsync(new CreateCommentCommand(publicPost.Id, "Hi"));
        await new PostExtrasService(db, user, sent, new MemoryPhotoStore(), new MediaLinks("test", TimeProvider.System)).SetReactionAsync(publicPost.Id, "Love");
        await new PostExtrasService(db, user, sent, new MemoryPhotoStore(), new MediaLinks("test", TimeProvider.System)).SetReactionAsync(feedPost.Id, "Love");

        Assert.Equal(
            [$"/posts/{publicPost.Id}", $"/posts/{publicPost.Id}", $"/posts/{feedPost.Id}"],
            sent.Links);
    }

    private CommentRepository Comments(User user) => new(db, new CurrentUser(user));
    private PostExtrasService Extras(User user) => new(db, new CurrentUser(user), new NoNotifications(),
        new MemoryPhotoStore(), new MediaLinks("test", TimeProvider.System));

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    private sealed class CurrentUser(User user) : ICurrentUser
    {
        public Guid UserId => user.Id;
        public string DisplayName => user.DisplayName;
    }

    private sealed class RecordingNotifications : INotificationService
    {
        public List<string?> Links { get; } = [];

        public Task NotifyAsync(Guid userId, NotificationType type, string message,
            string? link = null, CancellationToken ct = default)
        {
            Links.Add(link);
            return Task.CompletedTask;
        }
    }

    private sealed class NoNotifications : INotificationService
    {
        public Task NotifyAsync(Guid userId, NotificationType type, string message,
            string? link = null, CancellationToken ct = default) => Task.CompletedTask;
    }
}
