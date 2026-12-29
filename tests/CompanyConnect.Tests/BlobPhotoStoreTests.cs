using Azure.Storage.Blobs;
using CompanyConnect.Domain.Entities;
using CompanyConnect.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CompanyConnect.Tests;

// Needs the Azurite emulator, which the CI starts. Skipped elsewhere unless PHOTOS_TEST_STORAGE is set.
public sealed class StorageFactAttribute : FactAttribute
{
    public static string? ConnectionString => Environment.GetEnvironmentVariable("PHOTOS_TEST_STORAGE");

    public StorageFactAttribute()
    {
        if (string.IsNullOrEmpty(ConnectionString)) Skip = "PHOTOS_TEST_STORAGE is not set.";
    }
}

public sealed class BlobPhotoStoreTests
{
    [StorageFact]
    public async Task Cleanup_ErasesOnlyFilesThatNothingUses()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var container = new BlobContainerClient(StorageFactAttribute.ConnectionString, $"test-{Guid.NewGuid():N}");
        var store = new BlobPhotoStore(container, NullLogger<BlobPhotoStore>.Instance);
        var anyAge = TimeSpan.FromMinutes(-5);

        var avatar = await store.SaveAsync([1, 2, 3], "image/png");
        var orphan = await store.SaveAsync([4, 5, 6], "image/png");
        Assert.Empty(avatar.Data);
        Assert.Equal([1, 2, 3], (await store.LoadAsync([], avatar.BlobName))!);
        Assert.Equal([7], (await store.LoadAsync([7], null))!);

        // No photo known at all: more likely the wrong database than a storage full of orphans.
        Assert.Equal(0, await store.DeleteOrphansAsync(db, anyAge));

        var ann = new User { DisplayName = "Ann", Email = "ann@company.com" };
        db.DomainUsers.Add(ann);
        db.UserAvatars.Add(new UserAvatar { UserId = ann.Id, ContentType = "image/png", BlobName = avatar.BlobName });
        await db.SaveChangesAsync();

        // One file in each other table: the cleanup must know them all.
        var used = new List<string>();
        async Task<string> FileAsync()
        {
            used.Add((await store.SaveAsync([1], "image/png")).BlobName!);
            return used[^1];
        }
        var post = new Post { AuthorId = ann.Id, Content = "Files" };
        var talk = new Conversation { DirectKey = "a:b" };
        var message = new ChatMessage { ConversationId = talk.Id, SenderId = ann.Id };
        db.AddRange(post, talk, message);
        db.PostImages.Add(new PostImage { PostId = post.Id, ContentType = "image/png", BlobName = await FileAsync() });
        db.PostDocuments.Add(new PostDocument { PostId = post.Id, FileName = "a.pdf", ContentType = "application/pdf", BlobName = await FileAsync() });
        db.ChatImages.Add(new ChatImage { MessageId = message.Id, ContentType = "image/png", BlobName = await FileAsync() });
        await db.SaveChangesAsync();

        Assert.Equal(0, await store.DeleteOrphansAsync(db, TimeSpan.FromHours(1)));
        Assert.Equal(1, await store.DeleteOrphansAsync(db, anyAge));
        Assert.Null(await store.LoadAsync([], orphan.BlobName));
        Assert.NotNull(await store.LoadAsync([], avatar.BlobName));
        foreach (var name in used)
            Assert.NotNull(await store.LoadAsync([], name));
        await container.DeleteAsync();
    }
}
