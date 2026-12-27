using CompanyConnect.Application.Events;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using CompanyConnect.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Tests;

public sealed class EventTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly AppDbContext db;
    private readonly FakeClock clock = new();
    private readonly RecordingNotifications sent = new();
    private readonly User ann = new() { DisplayName = "Ann", Email = "ann@company.com" };
    private readonly User bob = new() { DisplayName = "Bob", Email = "bob@company.com" };
    private readonly Group board;

    public EventTests()
    {
        connection.Open();
        db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        db.Database.EnsureCreated();
        board = new Group { Name = "Board", OwnerId = ann.Id };
        db.DomainUsers.AddRange(ann, bob);
        db.Groups.Add(board);
        db.GroupMembers.Add(new GroupMember { GroupId = board.Id, UserId = ann.Id });
        db.SaveChanges();
    }

    [Fact]
    public async Task Create_TrimsAndRegistersTheOrganizer()
    {
        var created = await Events(ann).CreateAsync(InDays(3) with { Title = "  Picnic " });

        Assert.Equal("Picnic", created.Title);
        Assert.Equal(EventResponse.Going, created.MyResponse);
        Assert.Equal(1, created.GoingCount);
    }

    [Fact]
    public async Task InvalidEvents_AreRejected()
    {
        var valid = InDays(3);
        SaveEventCommand[] invalid =
        [
            valid with { Title = " " },
            valid with { Title = new string('x', EventRules.MaxTitleLength + 1) },
            valid with { EndsAt = valid.StartsAt },
            valid with { EndsAt = valid.StartsAt.AddDays(40) },
            InDays(-3)
        ];

        foreach (var command in invalid)
            await Assert.ThrowsAsync<ArgumentException>(() => Events(ann).CreateAsync(command));
    }

    [Fact]
    public async Task PrivateGroupEvents_AreForMembersOnly()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            Events(bob).CreateAsync(InDays(3) with { GroupId = board.Id }));
        var secret = await Events(ann).CreateAsync(InDays(3) with { GroupId = board.Id });

        Assert.Single(await List(ann));
        Assert.Empty(await List(bob));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Events(bob).GetEventAsync(secret.Id));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Events(bob).RespondAsync(secret.Id, EventResponse.Going));
    }

    [Fact]
    public async Task Respond_ReplacesThePreviousAnswer()
    {
        var created = await Events(ann).CreateAsync(InDays(3));
        await Events(bob).RespondAsync(created.Id, EventResponse.Going);
        await Events(bob).RespondAsync(created.Id, EventResponse.Maybe);

        var details = await Events(bob).GetEventAsync(created.Id);
        Assert.Equal((1, 1), (details.Event.GoingCount, details.Event.MaybeCount));
        Assert.Equal(EventResponse.Maybe, details.Event.MyResponse);
        Assert.Equal(2, details.Attendees.Count);
    }

    [Fact]
    public async Task OnlyTheOrganizer_EditsOrCancels_ExceptAdministrators()
    {
        var created = await Events(ann).CreateAsync(InDays(3));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Events(bob).UpdateAsync(created.Id, InDays(4)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Events(bob).DeleteAsync(created.Id, asAdmin: false));
        await Events(bob).DeleteAsync(created.Id, asAdmin: true);

        Assert.Empty(await List(ann));
        Assert.Equal(0, await db.EventAttendees.CountAsync());
        Assert.Equal(ann.Id, Assert.Single(sent.Items).UserId);
    }

    [Fact]
    public async Task Attendees_HearAboutANewDate_ButNotAboutANewTitle()
    {
        var created = await Events(ann).CreateAsync(InDays(3));
        await Events(bob).RespondAsync(created.Id, EventResponse.Going);

        await Events(ann).UpdateAsync(created.Id, InDays(3) with { Title = "Better title" });
        Assert.Empty(sent.Items);

        await Events(ann).UpdateAsync(created.Id, InDays(4));
        Assert.Equal(bob.Id, Assert.Single(sent.Items).UserId);
    }

    [Fact]
    public async Task Reminders_AreSentOnce_ToPeopleWhoMayCome()
    {
        var created = await Events(ann).CreateAsync(InDays(3));
        await Events(bob).RespondAsync(created.Id, EventResponse.Declined);
        Assert.Equal(0, await Events(ann).SendRemindersAsync());

        clock.Now = clock.Now.AddDays(2.5);
        Assert.Equal(1, await Events(ann).SendRemindersAsync());
        Assert.Equal(0, await Events(ann).SendRemindersAsync());

        var reminder = Assert.Single(sent.Items);
        Assert.Equal((ann.Id, $"/events/{created.Id}"), (reminder.UserId, reminder.Link));
    }

    [Fact]
    public async Task Reminders_FollowANewDate_AndSkipFormerMembers()
    {
        db.GroupMembers.Add(new GroupMember { GroupId = board.Id, UserId = bob.Id });
        await db.SaveChangesAsync();
        var created = await Events(ann).CreateAsync(InDays(3) with { GroupId = board.Id });
        await Events(bob).RespondAsync(created.Id, EventResponse.Going);
        clock.Now = clock.Now.AddDays(2.5);
        Assert.Equal(2, await Events(ann).SendRemindersAsync());

        await Events(ann).UpdateAsync(created.Id, InDays(10));
        await db.GroupMembers.Where(m => m.UserId == bob.Id).ExecuteDeleteAsync();
        clock.Now = clock.Now.AddDays(9.5);
        Assert.Equal(1, await Events(ann).SendRemindersAsync());
    }

    [Fact]
    public async Task DeletingAGroup_DeletesItsEvents()
    {
        await Events(ann).CreateAsync(InDays(3) with { GroupId = board.Id });
        await Events(ann).CreateAsync(InDays(3) with { Title = "For everyone" });

        await new CommunityService(db, new CurrentUser(ann)).DeleteGroupAsync(board.Id);

        Assert.Equal("For everyone", Assert.Single(await List(ann)).Title);
    }

    private SaveEventCommand InDays(int days)
    {
        var start = clock.Now.UtcDateTime.AddDays(days);
        return new SaveEventCommand("Picnic", "", "Park", start, start.AddHours(2));
    }

    private EventService Events(User user) => new(db, new CurrentUser(user), sent, clock);

    private Task<IReadOnlyList<EventDto>> List(User user)
        => Events(user).GetEventsAsync(clock.Now.UtcDateTime, clock.Now.UtcDateTime.AddDays(30));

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

    private sealed class RecordingNotifications : INotificationService
    {
        public List<(Guid UserId, string Message, string? Link)> Items { get; } = [];

        public Task NotifyAsync(Guid userId, NotificationType type, string message,
            string? link = null, CancellationToken ct = default)
        {
            Items.Add((userId, message, link));
            return Task.CompletedTask;
        }
    }
}
