using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using CompanyConnect.Application.Media;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CompanyConnect.Infrastructure;

// Without any setting: the photos stay in the database. Simple, and enough on a development machine.
public sealed class DatabasePhotoStore(ILogger<DatabasePhotoStore> logger) : IPhotoStore
{
    public Task<StoredPhoto> SaveAsync(byte[] data, string contentType, CancellationToken ct = default)
        => Task.FromResult(new StoredPhoto(data, null));

    public Task<byte[]?> LoadAsync(byte[] data, string? blobName, CancellationToken ct = default)
    {
        if (blobName is null)
            return Task.FromResult<byte[]?>(data);
        logger.LogError("A photo is in Azure Blob Storage, but the Photos settings are missing.");
        return Task.FromResult<byte[]?>(null);
    }
}

// A private container: only the API reads it, and it checks who is asking first.
public sealed class BlobPhotoStore(BlobContainerClient container, ILogger<BlobPhotoStore> logger) : IPhotoStore
{
    private const string Prefix = "p/";

    private readonly SemaphoreSlim creating = new(1, 1);
    private bool exists;

    public async Task<StoredPhoto> SaveAsync(byte[] data, string contentType, CancellationToken ct = default)
    {
        await EnsureContainerAsync(ct);
        var name = $"{Prefix}{Guid.NewGuid():N}";
        await container.GetBlobClient(name).UploadAsync(
            BinaryData.FromBytes(data),
            new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType } },
            ct);
        return new StoredPhoto([], name);
    }

    public async Task<byte[]?> LoadAsync(byte[] data, string? blobName, CancellationToken ct = default)
    {
        if (blobName is null)
            return data;   // saved before the move to Azure
        try
        {
            var file = await container.GetBlobClient(blobName).DownloadContentAsync(ct);
            return file.Value.Content.ToArray();
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            logger.LogWarning("The photo {Name} is missing from the storage.", blobName);
            return null;
        }
    }

    // Deleting a post, a group or a message removes the row at once: the photo can no longer be opened.
    // This erases the file itself, whatever the way its row disappeared.
    // EVERY table with a BlobName must be listed here, or its files would be erased.
    public async Task<int> DeleteOrphansAsync(AppDbContext db, TimeSpan minimumAge, CancellationToken ct = default)
    {
        await EnsureContainerAsync(ct);
        // A container shared by mistake with another database would look full of orphans.
        if (!await db.PostImages.AnyAsync(i => i.BlobName != null, ct)
            && !await db.PostDocuments.AnyAsync(d => d.BlobName != null, ct)
            && !await db.ChatImages.AnyAsync(i => i.BlobName != null, ct)
            && !await db.UserAvatars.AnyAsync(a => a.BlobName != null, ct))
            return 0;

        var limit = DateTimeOffset.UtcNow - minimumAge;   // a recent file may still be waiting for its row
        var deleted = 0;
        var batch = new List<string>();
        await foreach (var blob in container.GetBlobsAsync(new GetBlobsOptions { Prefix = Prefix }, ct))
        {
            if (blob.Properties.CreatedOn is not { } createdOn || createdOn > limit) continue;
            batch.Add(blob.Name);
            if (batch.Count < 200) continue;
            deleted += await DeleteUnusedAsync(db, batch, ct);
            batch.Clear();
        }
        return deleted + await DeleteUnusedAsync(db, batch, ct);
    }

    private async Task<int> DeleteUnusedAsync(AppDbContext db, List<string> names, CancellationToken ct)
    {
        if (names.Count == 0) return 0;
        var used = (await db.PostImages.Where(i => names.Contains(i.BlobName!)).Select(i => i.BlobName)
                .Concat(db.PostDocuments.Where(d => names.Contains(d.BlobName!)).Select(d => d.BlobName))
                .Concat(db.ChatImages.Where(i => names.Contains(i.BlobName!)).Select(i => i.BlobName))
                .Concat(db.UserAvatars.Where(a => names.Contains(a.BlobName!)).Select(a => a.BlobName))
                .ToListAsync(ct))
            .ToHashSet();
        var unused = names.Where(n => !used.Contains(n)).ToList();
        foreach (var name in unused)
            await container.DeleteBlobIfExistsAsync(name, cancellationToken: ct);
        return unused.Count;
    }

    private async Task EnsureContainerAsync(CancellationToken ct)
    {
        if (exists) return;
        await creating.WaitAsync(ct);
        try
        {
            if (!exists) await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: ct);
            exists = true;
        }
        finally
        {
            creating.Release();
        }
    }
}

public sealed class PhotoCleanupWorker(
    BlobPhotoStore store, IServiceScopeFactory scopes, ILogger<PhotoCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var deleted = await store.DeleteOrphansAsync(
                    scope.ServiceProvider.GetRequiredService<AppDbContext>(), TimeSpan.FromHours(1), stoppingToken);
                if (deleted > 0) logger.LogInformation("Erased {Count} photos that nothing uses any more.", deleted);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not clean the photo storage. It will be tried again in an hour.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

public static class PhotoStorage
{
    // Photos:ContainerUri       https://<account>.blob.core.windows.net/<container>, with the managed identity (Azure)
    // Photos:ConnectionString   for the local emulator, Azurite
    // neither                   the database
    public static IServiceCollection AddPhotoStorage(this IServiceCollection services, IConfiguration configuration)
    {
        var uri = configuration["Photos:ContainerUri"];
        var connectionString = configuration["Photos:ConnectionString"];
        BlobContainerClient? container =
            !string.IsNullOrWhiteSpace(uri) ? new BlobContainerClient(new Uri(uri), new DefaultAzureCredential())
            : !string.IsNullOrWhiteSpace(connectionString) ? new BlobContainerClient(connectionString, "photos")
            : null;

        if (container is null)
            return services.AddSingleton<IPhotoStore, DatabasePhotoStore>();

        services.AddSingleton(container);
        services.AddSingleton<BlobPhotoStore>();
        services.AddSingleton<IPhotoStore>(provider => provider.GetRequiredService<BlobPhotoStore>());
        return services.AddHostedService<PhotoCleanupWorker>();
    }
}
