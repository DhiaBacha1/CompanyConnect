using CompanyConnect.Application.Chat;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using CompanyConnect.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CompanyConnect.Tests;

public sealed class ChatTests : IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly AppDbContext db;
    private readonly FakeClock clock = new();
    private readonly Recorder sent = new();
    private readonly PresenceTracker presence = new();
    private readonly MemoryPhotoStore photos = new();
    private readonly User ann = new() { DisplayName = "Ann", Email = "ann@company.com" };
    private readonly User bob = new() { DisplayName = "Bob", Email = "bob@company.com" };
    private readonly User eve = new() { DisplayName = "Eve", Email = "eve@company.com" };

    public ChatTests()
    {
        connection.Open();
        db = new SqliteAppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        db.DomainUsers.AddRange(ann, bob, eve);
        db.SaveChanges();
    }

    [Fact]
    public async Task TwoPeople_ShareOneConversation_ListedOnceSomebodyWrites()
    {
        var fromAnn = await Chat(ann).OpenAsync(bob.Id);
        var fromBob = await Chat(bob).OpenAsync(ann.Id);
        Assert.Equal(fromAnn.Id, fromBob.Id);
        Assert.Equal(("Bob", "Ann"), (fromAnn.OtherName, fromBob.OtherName));
        Assert.Empty(await Chat(bob).GetConversationsAsync());

        await SendAsync(ann, fromAnn.Id, " Hello ");

        var listed = Assert.Single(await Chat(bob).GetConversationsAsync());
        Assert.Equal(("Hello", 1), (listed.LastMessage!.Text, listed.Unread));
        await Assert.ThrowsAsync<ArgumentException>(() => Chat(ann).OpenAsync(ann.Id));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Chat(ann).OpenAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Outsiders_CanDoNothing()
    {
        var id = (await Chat(ann).OpenAsync(bob.Id)).Id;
        var message = await Chat(ann).SendAsync(id, "Secret", new UploadedImage(Png, "a.png"));
        Func<Task>[] attempts =
        [
            () => Chat(eve).GetConversationAsync(id),
            () => Chat(eve).GetMessagesAsync(id, null, 30),
            () => Chat(eve).SendAsync(id, "Hi", null),
            () => Chat(eve).MarkReadAsync(id, message.Id),
            () => Chat(eve).ReactAsync(message.Id, "👍"),
            () => Chat(eve).UnsendAsync(message.Id),
            () => Chat(eve).GetImageAsync(message.Id)
        ];

        foreach (var attempt in attempts)
            await Assert.ThrowsAsync<KeyNotFoundException>(attempt);
        Assert.Empty(await Chat(eve).GetConversationsAsync());
        Assert.Equal(0, await Chat(eve).CountUnreadAsync());
        Assert.DoesNotContain(eve.Id, sent.Recipients);
    }

    [Fact]
    public async Task Reading_ClearsTheCounter_AndTellsTheSenderOnce()
    {
        var id = (await Chat(ann).OpenAsync(bob.Id)).Id;
        await SendAsync(ann, id, "One");
        await SendAsync(ann, id, "Two");
        Assert.Equal((1, 0), (await Chat(bob).CountUnreadAsync(), await Chat(ann).CountUnreadAsync()));
        Assert.Equal(2, (await Chat(bob).GetConversationAsync(id)).Unread);

        var messages = (await Chat(bob).GetMessagesAsync(id, null, 10)).Messages;
        await Chat(bob).MarkReadAsync(id, messages[0].Id);
        Assert.Equal(1, (await Chat(bob).GetConversationAsync(id)).Unread);   // the second is not on the screen yet

        var last = messages[1];
        await Chat(bob).MarkReadAsync(id, last.Id);
        await Chat(bob).MarkReadAsync(id, last.Id);
        await Chat(bob).MarkReadAsync(id, messages[0].Id);

        Assert.Equal(0, await Chat(bob).CountUnreadAsync());
        Assert.Equal(2, sent.Reads);
        Assert.Equal(last.SentAt, (await Chat(ann).GetConversationAsync(id)).OtherReadAt);
    }

    [Fact]
    public async Task Messages_ArePagedFromTheNewest()
    {
        var id = (await Chat(ann).OpenAsync(bob.Id)).Id;
        for (var i = 1; i <= 5; i++)
            await SendAsync(i % 2 == 0 ? ann : bob, id, $"{i}");

        var newest = await Chat(ann).GetMessagesAsync(id, null, 2);
        var older = await Chat(ann).GetMessagesAsync(id, newest.Messages[0].Id, 3);

        Assert.Equal(["4", "5"], newest.Messages.Select(m => m.Text));
        Assert.Equal(["1", "2", "3"], older.Messages.Select(m => m.Text));
        Assert.Equal((true, false), (newest.HasMore, older.HasMore));
    }

    [Fact]
    public async Task EmptyLongOrFakeContent_IsRejected()
    {
        var id = (await Chat(ann).OpenAsync(bob.Id)).Id;
        await Assert.ThrowsAsync<ArgumentException>(() => Chat(ann).SendAsync(id, "  ", null));
        await Assert.ThrowsAsync<ArgumentException>(() => Chat(ann).SendAsync(id, new string('x', 2001), null));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            Chat(ann).SendAsync(id, null, new UploadedImage("<svg>"u8.ToArray(), "photo.png")));
    }

    [Fact]
    public async Task Unsending_ErasesTheTextThePhotoAndTheReactions()
    {
        var id = (await Chat(ann).OpenAsync(bob.Id)).Id;
        var message = await Chat(ann).SendAsync(id, "Oops", new UploadedImage(Png, "a.png"));
        await Chat(bob).ReactAsync(message.Id, "😂");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Chat(bob).UnsendAsync(message.Id));

        await Chat(ann).UnsendAsync(message.Id);

        var left = (await Chat(bob).GetMessagesAsync(id, null, 10)).Messages.Single();
        Assert.Equal(("", true, false, 0), (left.Text, left.IsDeleted, left.HasImage, left.Reactions.Count));
        Assert.Equal(0, await db.ChatImages.CountAsync());
        Assert.Equal(0, await Chat(bob).CountUnreadAsync());
        await Assert.ThrowsAsync<ArgumentException>(() => Chat(bob).ReactAsync(message.Id, "👍"));
    }

    [Fact]
    public async Task OneReactionPerPerson_CanChangeOrDisappear()
    {
        var id = (await Chat(ann).OpenAsync(bob.Id)).Id;
        var message = await Chat(ann).SendAsync(id, "Done!", null);
        await Chat(bob).ReactAsync(message.Id, "👍");
        await Chat(bob).ReactAsync(message.Id, "🎉");
        Assert.Equal("🎉", Assert.Single((await Chat(ann).GetMessagesAsync(id, null, 1)).Messages[0].Reactions).Emoji);

        await Chat(bob).ReactAsync(message.Id, null);
        Assert.Empty((await Chat(ann).GetMessagesAsync(id, null, 1)).Messages[0].Reactions);
        await Assert.ThrowsAsync<ArgumentException>(() => Chat(bob).ReactAsync(message.Id, "<b>"));
    }

    [Fact]
    public async Task DeactivatedPeople_KeepTheirHistory_ButReceiveNothing()
    {
        var id = (await Chat(ann).OpenAsync(bob.Id)).Id;
        await SendAsync(ann, id, "See you");
        db.Users.Add(new ApplicationUser
        {
            Id = bob.Id, UserName = bob.Email, Email = bob.Email, DisplayName = "Bob",
            LockoutEnabled = true, LockoutEnd = DateTimeOffset.MaxValue
        });
        await db.SaveChangesAsync();

        Assert.False((await Chat(ann).GetConversationAsync(id)).CanReply);
        Assert.Single((await Chat(ann).GetMessagesAsync(id, null, 10)).Messages);
        await Assert.ThrowsAsync<ArgumentException>(() => Chat(ann).SendAsync(id, "Still there?", null));
        await Assert.ThrowsAsync<ArgumentException>(() => Chat(eve).OpenAsync(bob.Id));
    }

    [Fact]
    public void Presence_LastsUntilTheLastTabCloses()
    {
        var closed = 0;
        Assert.True(presence.Connect(ann.Id, "1", () => closed++));
        Assert.False(presence.Connect(ann.Id, "2", () => closed++));
        presence.Close(ann.Id);
        presence.Close(bob.Id);
        Assert.Equal(2, closed);   // a deactivated account loses all its tabs
        Assert.False(presence.Disconnect(ann.Id, "1"));
        Assert.True(presence.IsOnline(ann.Id));
        Assert.True(presence.Disconnect(ann.Id, "2"));
        Assert.False(presence.IsOnline(ann.Id));
        Assert.False(presence.Disconnect(ann.Id, "2"));
    }

    [Fact]
    public async Task Presence_IsHiddenUntilSomebodyWrites()
    {
        presence.Connect(bob.Id, "1", () => { });
        var id = (await Chat(ann).OpenAsync(bob.Id)).Id;
        Assert.False((await Chat(ann).GetConversationAsync(id)).OtherOnline);

        await SendAsync(ann, id, "Hello");
        Assert.True((await Chat(ann).GetConversationAsync(id)).OtherOnline);
    }

    private async Task SendAsync(User from, Guid conversationId, string text)
    {
        clock.Now = clock.Now.AddSeconds(1);
        await Chat(from).SendAsync(conversationId, text, null);
    }

    private ChatService Chat(User user) => new(db, new CurrentUser(user), sent, presence, clock, photos);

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

    private sealed class Recorder : IChatPublisher
    {
        public List<Guid> Recipients { get; } = [];
        public int Reads { get; private set; }

        public Task MessageAsync(IEnumerable<Guid> userIds, ChatMessageDto message, bool isNew, CancellationToken ct = default)
        {
            Recipients.AddRange(userIds);
            return Task.CompletedTask;
        }

        public Task ReadAsync(IEnumerable<Guid> userIds, Guid conversationId, Guid readerId, DateTime readAt, CancellationToken ct = default)
        {
            Recipients.AddRange(userIds);
            Reads++;
            return Task.CompletedTask;
        }
    }

    // SQLite cannot compare DateTimeOffset values, which the filter on deactivated accounts does.
    private sealed class SqliteAppDbContext(DbContextOptions<AppDbContext> options) : AppDbContext(options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder builder)
            => builder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }
}
