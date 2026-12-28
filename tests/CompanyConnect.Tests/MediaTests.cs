using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Media;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using CompanyConnect.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Tests;

// Keeps the photos in memory, as an external storage would.
internal sealed class MemoryPhotoStore : IPhotoStore
{
    public Dictionary<string, byte[]> Files { get; } = [];

    public Task<StoredPhoto> SaveAsync(byte[] data, string contentType, CancellationToken ct = default)
    {
        var name = $"p/{Files.Count}";
        Files[name] = data;
        return Task.FromResult(new StoredPhoto([], name));
    }

    public Task<byte[]?> LoadAsync(byte[] data, string? blobName, CancellationToken ct = default)
        => Task.FromResult(blobName is null ? data : Files.GetValueOrDefault(blobName));
}

public sealed class MediaTests : IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private const string Secret = "a-test-secret-that-is-long-enough-1234567890";

    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly FakeClock clock = new();
    private readonly MediaLinks links;

    public MediaTests() => links = new MediaLinks(Secret, clock);

    [Fact]
    public void ALink_OpensOnePhoto_ForAFewHours()
    {
        var id = Guid.NewGuid();
        var token = links.ForPostImage(id);

        Assert.True(links.IsValidForPostImage(id, token));
        Assert.False(links.IsValidForPostImage(Guid.NewGuid(), token));
        clock.Now = clock.Now.AddHours(9.9);
        Assert.True(links.IsValidForPostImage(id, token));
        clock.Now = clock.Now.AddHours(0.2);
        Assert.False(links.IsValidForPostImage(id, token));
    }

    [Fact]
    public void TheSameLink_ComesBack_SoThatBrowsersCacheThePhoto()
    {
        var id = Guid.NewGuid();
        clock.Now = new DateTimeOffset(2026, 6, 1, 4, 5, 0, TimeSpan.Zero);
        var token = links.ForPostImage(id);
        clock.Now = clock.Now.AddHours(3.5);
        Assert.Equal(token, links.ForPostImage(id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("99999999999.")]
    [InlineData("99999999999.AAAA")]
    [InlineData("a.b.c")]
    [InlineData("-1.é")]
    public void ForgedLinks_AreRefused(string? token)
    {
        Assert.False(links.IsValidForPostImage(Guid.NewGuid(), token));
        Assert.False(links.IsValidForAvatars(token));
    }

    [Fact]
    public void LinksOfAnotherKindOrAnotherSecret_AreRefused()
    {
        var id = Guid.NewGuid();
        var avatars = links.ForAvatars(id, clock.Now.AddHours(8));
        Assert.True(links.IsValidForAvatars(avatars));
        Assert.False(links.IsValidForAvatars(avatars.Replace(id.ToString("N"), Guid.NewGuid().ToString("N"))));
        Assert.False(links.IsValidForPostImage(id, avatars[33..]));

        var other = new MediaLinks(Secret + "x", clock);
        Assert.False(other.IsValidForPostImage(id, links.ForPostImage(id)));
        clock.Now = clock.Now.AddHours(8);
        Assert.False(links.IsValidForAvatars(avatars));
    }

    [Fact]
    public async Task Photos_GoToTheStorage_AndOldOnesStayReadable()
    {
        connection.Open();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var ann = new User { DisplayName = "Ann", Email = "ann@company.com" };
        var eve = new User { DisplayName = "Eve", Email = "eve@company.com" };
        var board = new Group { Name = "Board", OwnerId = ann.Id };
        var post = new Post { AuthorId = ann.Id, GroupId = board.Id, Content = "Plans" };
        var old = new PostImage { PostId = post.Id, ContentType = "image/png", Data = Png, SortOrder = 9 };
        db.DomainUsers.AddRange(ann, eve);
        db.Groups.Add(board);
        db.GroupMembers.Add(new GroupMember { GroupId = board.Id, UserId = ann.Id });
        db.Posts.Add(post);
        db.PostImages.Add(old);
        await db.SaveChangesAsync();
        var store = new MemoryPhotoStore();
        PostExtrasService Extras(User user) => new(db, new CurrentUser(user), new NoNotifications(), store, links);

        await Extras(ann).AttachAsync(post.Id, await Extras(ann).StoreAsync([new UploadedImage(Png, "a.png")], []));

        var saved = await db.PostImages.AsNoTracking().SingleAsync(i => i.Id != old.Id);
        Assert.Empty(saved.Data);
        Assert.Equal(Png, store.Files[saved.BlobName!]);
        Assert.Equal(Png, (await Extras(ann).GetImageAsync(saved.Id))!.Data);
        Assert.Equal(Png, (await Extras(ann).GetImageAsync(old.Id))!.Data);

        // Only members receive the links.
        var images = (await Extras(ann).GetExtrasAsync([post.Id])).Single().Images;
        Assert.All(images, i => Assert.True(links.IsValidForPostImage(i.Id, i.Token)));
        Assert.Equal(2, images.Count);
        Assert.Empty((await Extras(eve).GetExtrasAsync([post.Id])).Single().Images);

        store.Files.Clear();
        Assert.Null(await Extras(ann).GetImageAsync(saved.Id));
    }

    public void Dispose() => connection.Dispose();

    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 6, 1, 6, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class CurrentUser(User user) : ICurrentUser
    {
        public Guid UserId => user.Id;
        public string DisplayName => user.DisplayName;
    }

    private sealed class NoNotifications : INotificationService
    {
        public Task NotifyAsync(Guid userId, NotificationType type, string message,
            string? link = null, CancellationToken ct = default) => Task.CompletedTask;
    }
}
