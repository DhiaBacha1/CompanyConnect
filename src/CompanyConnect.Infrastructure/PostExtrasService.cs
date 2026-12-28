using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Media;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class PostExtrasService(
    AppDbContext db,
    ICurrentUser currentUser,
    INotificationService notifications,
    IPhotoStore photos,
    MediaLinks links) : IPostExtrasService
{
    public const int MaxImages = 4;
    public const int MaxImageBytes = 5 * 1024 * 1024;

    // =====================================================================
    //  Reactions + photos of a page of posts
    // =====================================================================

    public async Task<IReadOnlyList<PostExtrasDto>> GetExtrasAsync(
     IReadOnlyCollection<Guid> postIds, CancellationToken ct = default)
    {
        var requested = postIds.Distinct().Take(100).ToList();
        if (requested.Count == 0)
            return [];
        var userId = currentUser.UserId;

        // Posts the user may not see come back empty, exactly like posts that do not exist.
        var ids = await db.VisiblePosts(userId)
            .Where(p => requested.Contains(p.Id))
            .Select(p => p.Id)
            .ToListAsync(ct);

        var counts = await db.Reactions.AsNoTracking()
            .Where(r => ids.Contains(r.PostId))
            .GroupBy(r => new { r.PostId, r.Type })
            .Select(g => new { g.Key.PostId, g.Key.Type, Count = g.Count() })
            .ToListAsync(ct);

        var mine = await db.Reactions.AsNoTracking()
            .Where(r => ids.Contains(r.PostId) && r.UserId == userId)
            .Select(r => new { r.PostId, r.Type })
            .ToListAsync(ct);

        var images = await db.PostImages.AsNoTracking()
            .Where(i => ids.Contains(i.PostId))
            .OrderBy(i => i.SortOrder).ThenBy(i => i.CreatedAt)
            .Select(i => new { i.PostId, i.Id })
            .ToListAsync(ct);

        var documents = await db.PostDocuments.AsNoTracking()
            .Where(d => ids.Contains(d.PostId))
            .OrderBy(d => d.SortOrder)
            .Select(d => new { d.PostId, d.Id, d.FileName, d.Size })   // never the bytes
            .ToListAsync(ct);

        var postMentions = await db.PostMentions.AsNoTracking()
            .Where(m => ids.Contains(m.PostId))
            .Select(m => new { m.PostId, m.MentionedUserId, m.Label })
            .ToListAsync(ct);

        var commentMentions = await (
                from m in db.CommentMentions.AsNoTracking()
                join c in db.Comments.AsNoTracking() on m.CommentId equals c.Id
                where ids.Contains(c.PostId)
                select new { c.PostId, m.CommentId, m.MentionedUserId, m.Label })
            .ToListAsync(ct);

        var polls = await db.LoadPollsAsync(ids, userId, DateTime.UtcNow, ct);
        var saved = (await db.SavedPosts
                .Where(s => s.UserId == userId && ids.Contains(s.PostId))
                .Select(s => s.PostId)
                .ToListAsync(ct))
            .ToHashSet();

        return requested.Select(id => new PostExtrasDto(
            id,
            BuildCounts(counts.Where(c => c.PostId == id).Select(c => (c.Type, c.Count))),
            mine.Where(m => m.PostId == id)
                .Select(m => ReactionTypes.Normalize(m.Type))
                .FirstOrDefault(t => t is not null),
            images.Where(i => i.PostId == id).Select(i => new PostImageLink(i.Id, links.ForPostImage(i.Id))).ToList(),
            postMentions.Where(m => m.PostId == id)
                .Select(m => new MentionDto(m.MentionedUserId, m.Label)).ToList(),
            commentMentions.Where(m => m.PostId == id)
                .Select(m => new CommentMentionDto(m.CommentId, m.MentionedUserId, m.Label)).ToList(),
            polls.GetValueOrDefault(id),
            saved.Contains(id),
            documents.Where(d => d.PostId == id)
                .Select(d => new PostDocumentDto(d.Id, d.FileName, d.Size)).ToList())).ToList();
    }

    // =====================================================================
    //  Reactions
    // =====================================================================

    public async Task<ReactionResultDto> SetReactionAsync(Guid postId, string type, CancellationToken ct = default)
    {
        var normalized = ReactionTypes.Normalize(type)
            ?? throw new ArgumentException("Unsupported reaction type.");
        var userId = currentUser.UserId;

        var post = await db.VisiblePosts(userId).AsNoTracking()
            .Where(p => p.Id == postId)
            .Select(p => new { p.AuthorId })
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Post not found.");

        // One reaction per person and post: clicking the same one again removes it,
        // clicking another one replaces it.
        var existing = await db.Reactions
            .Where(r => r.PostId == postId && r.UserId == userId)
            .ToListAsync(ct);
        var sameAgain = existing.Any(r => string.Equals(r.Type, normalized, StringComparison.OrdinalIgnoreCase));

        db.Reactions.RemoveRange(existing);
        if (!sameAgain)
            db.Reactions.Add(new Reaction { PostId = postId, UserId = userId, Type = normalized });
        await db.SaveChangesAsync(ct);

        if (!sameAgain && post.AuthorId != userId)
            await notifications.NotifyAsync(
                post.AuthorId,
                NotificationType.Reaction,
                $"{currentUser.DisplayName} reacted {ReactionTypes.Emoji(normalized)} to your post.",
                PostLinks.For(postId),
                ct);

        var extras = (await GetExtrasAsync([postId], ct)).First();
        return new ReactionResultDto(postId, extras.Reactions, extras.MyReaction);
    }

    // =====================================================================
    //  Photos and documents
    // =====================================================================

    private static void ValidateImages(IReadOnlyList<UploadedImage> images)
    {
        if (images.Count > MaxImages)
            throw new ArgumentException($"A post can have at most {MaxImages} photos.");

        foreach (var image in images)
        {
            if (image.Data.Length == 0)
                throw new ArgumentException($"“{image.FileName}” is empty.");
            if (image.Data.Length > MaxImageBytes)
                throw new ArgumentException($"“{image.FileName}” is larger than 5 MB.");
            if (DetectImageType(image.Data) is null)
                throw new ArgumentException($"“{image.FileName}” is not a supported image (JPEG, PNG, WebP or GIF).");
        }
    }

    // Files stored for a post that is then refused are erased later, by the cleanup of the storage.
    public async Task<PostMedia> StoreAsync(IReadOnlyList<UploadedImage> images,
        IReadOnlyList<UploadedDocument> documents, CancellationToken ct = default)
    {
        ValidateImages(images);
        DocumentRules.Validate(documents);
        if (images.Sum(i => (long)i.Data.Length) + documents.Sum(d => (long)d.Data.Length) > DocumentRules.MaxTotalBytes)
            throw new ArgumentException("The photos and documents of a post cannot exceed 25 MB together.");

        var storedImages = new List<StoredFile>();
        foreach (var image in images)
            // Never trust the client's Content-Type: use the real file signature.
            storedImages.Add(await StoreAsync(image.Data, "", DetectImageType(image.Data)!, ct));

        var storedDocuments = new List<StoredFile>();
        foreach (var document in documents)
        {
            var name = DocumentRules.CleanName(document.FileName);
            storedDocuments.Add(await StoreAsync(document.Data, name, DocumentRules.ContentTypeOf(name), ct));
        }
        return new PostMedia(storedImages, storedDocuments);
    }

    private async Task<StoredFile> StoreAsync(byte[] data, string name, string contentType, CancellationToken ct)
        => new(await photos.SaveAsync(data, contentType, ct), name, contentType, data.Length);

    public async Task AttachAsync(Guid postId, PostMedia media, CancellationToken ct = default)
    {
        if (media.Images.Count + media.Documents.Count == 0)
            return;

        db.PostImages.AddRange(media.Images.Select((file, order) => new PostImage
        {
            PostId = postId,
            ContentType = file.ContentType,
            Data = file.Stored.Data,
            BlobName = file.Stored.BlobName,
            SortOrder = order
        }));
        db.PostDocuments.AddRange(media.Documents.Select((file, order) => new PostDocument
        {
            PostId = postId,
            FileName = file.FileName,
            ContentType = file.ContentType,
            Size = file.Size,
            Data = file.Stored.Data,
            BlobName = file.Stored.BlobName,
            SortOrder = order
        }));
        await db.SaveChangesAsync(ct);
    }

    public async Task<string> GetDocumentTokenAsync(Guid documentId, CancellationToken ct = default)
    {
        var visible = db.VisiblePosts(currentUser.UserId);
        if (!await db.PostDocuments.AnyAsync(d => d.Id == documentId && visible.Any(p => p.Id == d.PostId), ct))
            throw new KeyNotFoundException("Document not found.");
        return links.ForDocument(documentId);
    }

    // The caller has checked the signature of the address. A post hidden meanwhile is refused all the same.
    public async Task<PostDocumentFile?> GetDocumentAsync(Guid documentId, CancellationToken ct = default)
    {
        var document = await db.PostDocuments.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == documentId && !d.Post!.IsHidden, ct);
        var data = document is null ? null : await photos.LoadAsync(document.Data, document.BlobName, ct);
        return data is null ? null : new PostDocumentFile(data, document!.ContentType, document.FileName);
    }

    public async Task<PostImageFile?> GetImageAsync(Guid imageId, CancellationToken ct = default)
    {
        // Photos of a post hidden by a moderator are no longer served.
        var image = await db.PostImages.AsNoTracking()
            .Where(i => i.Id == imageId && !db.Posts.Any(p => p.Id == i.PostId && p.IsHidden))
            .FirstOrDefaultAsync(ct);

        var data = image is null ? null : await photos.LoadAsync(image.Data, image.BlobName, ct);
        return data is null ? null : new PostImageFile(data, image!.ContentType, image.CreatedAt);
    }

    // =====================================================================
    //  Helpers
    // =====================================================================

    private static List<ReactionCountDto> BuildCounts(IEnumerable<(string Type, int Count)> rows)
    {
        var totals = new Dictionary<string, int>();
        foreach (var (type, count) in rows)
        {
            var normalized = ReactionTypes.Normalize(type);
            if (normalized is null) continue;
            totals[normalized] = totals.GetValueOrDefault(normalized) + count;
        }

        // Always in the same order: Like, Love, Celebrate, Insightful, Funny.
        return ReactionTypes.All
            .Where(totals.ContainsKey)
            .Select(t => new ReactionCountDto(t, totals[t]))
            .ToList();
    }

    internal static string? DetectImageType(byte[] d)
    {
        if (d.Length >= 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF)
            return "image/jpeg";
        if (d.Length >= 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47
            && d[4] == 0x0D && d[5] == 0x0A && d[6] == 0x1A && d[7] == 0x0A)
            return "image/png";
        if (d.Length >= 12 && d[0] == 0x52 && d[1] == 0x49 && d[2] == 0x46 && d[3] == 0x46
            && d[8] == 0x57 && d[9] == 0x45 && d[10] == 0x42 && d[11] == 0x50)
            return "image/webp";
        if (d.Length >= 6 && d[0] == 0x47 && d[1] == 0x49 && d[2] == 0x46 && d[3] == 0x38
            && (d[4] == 0x37 || d[4] == 0x39) && d[5] == 0x61)
            return "image/gif";
        return null;
    }
}