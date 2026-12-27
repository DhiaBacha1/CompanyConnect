using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Moderation;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class ModerationService(
    AppDbContext db,
    ICurrentUser currentUser,
    INotificationService notifications,
    IMentionService mentions) : IModerationService
{
    private const int MaxDetailsLength = 500;

    // =====================================================================
    //  Members: edit / delete their own content
    // =====================================================================

    public async Task<PostDto> EditPostAsync(Guid postId, string content, CancellationToken ct = default)
    {
        var text = CleanContent(content, CreatePostHandler.MaxLength, "Post");
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == postId && !p.IsHidden, ct)
            ?? throw new KeyNotFoundException("Post not found.");
        if (post.AuthorId != currentUser.UserId)
            throw new UnauthorizedAccessException("You can only edit your own posts.");
        // Changing the question would change the meaning of the votes.
        if (post.Content != text && await db.PollVotes.AnyAsync(v => v.PostId == postId, ct))
            throw new ArgumentException("People have already voted, so this poll can no longer be edited.");

        post.Content = text;
        post.EditedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await mentions.SyncPostAsync(post.Id, ct);

        return new PostDto(post.Id, post.AuthorId, currentUser.DisplayName,
            post.Content, post.CreatedAt, post.GroupId, post.EditedAt);
    }

    public async Task DeletePostAsync(Guid postId, CancellationToken ct = default)
    {
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == postId, ct)
            ?? throw new KeyNotFoundException("Post not found.");
        if (post.AuthorId != currentUser.UserId)
            throw new UnauthorizedAccessException("You can only delete your own posts.");

        await RemovePostAsync(post, "Deleted by its author.", null, ct);
    }

    public async Task<CommentDto> EditCommentAsync(Guid commentId, string content, CancellationToken ct = default)
    {
        var text = CleanContent(content, CreateCommentHandler.MaxLength, "Comment");
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId && !c.IsHidden, ct)
            ?? throw new KeyNotFoundException("Comment not found.");
        if (comment.AuthorId != currentUser.UserId)
            throw new UnauthorizedAccessException("You can only edit your own comments.");

        comment.Content = text;
        comment.EditedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await mentions.SyncCommentAsync(comment.Id, ct);

        return new CommentDto(comment.Id, comment.PostId, comment.AuthorId,
            currentUser.DisplayName, comment.Content, comment.CreatedAt, comment.EditedAt);
    }

    public async Task DeleteCommentAsync(Guid commentId, CancellationToken ct = default)
    {
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId, ct)
            ?? throw new KeyNotFoundException("Comment not found.");
        if (comment.AuthorId != currentUser.UserId)
            throw new UnauthorizedAccessException("You can only delete your own comments.");

        await RemoveCommentAsync(comment, "Deleted by its author.", null, ct);
    }

    // =====================================================================
    //  Members: report content
    // =====================================================================

    public async Task ReportAsync(
        string targetType, Guid targetId, string reason, string? details, CancellationToken ct = default)
    {
        if (!Enum.TryParse<ReportTargetType>(targetType, true, out var type))
            throw new ArgumentException("Unknown content type.");
        if (!Enum.TryParse<ReportReason>(reason, true, out var parsedReason))
            throw new ArgumentException("Please choose a reason.");

        var text = (details ?? "").Trim();
        if (text.Length > MaxDetailsLength)
            throw new ArgumentException($"Details cannot exceed {MaxDetailsLength} characters.");
        if (parsedReason == ReportReason.Other && text.Length == 0)
            throw new ArgumentException("Please describe the problem.");

        var visiblePosts = db.VisiblePosts(currentUser.UserId);
        var authorId = type == ReportTargetType.Post
            ? await visiblePosts.Where(p => p.Id == targetId)
                .Select(p => (Guid?)p.AuthorId).FirstOrDefaultAsync(ct)
            : await db.Comments.Where(c => c.Id == targetId && !c.IsHidden && visiblePosts.Any(p => p.Id == c.PostId))
                .Select(c => (Guid?)c.AuthorId).FirstOrDefaultAsync(ct);

        if (authorId is null)
            throw new KeyNotFoundException("The content you are reporting no longer exists.");
        if (authorId == currentUser.UserId)
            throw new ArgumentException("You cannot report your own content.");

        var alreadyReported = await db.ContentReports.AnyAsync(r =>
            r.ReporterId == currentUser.UserId &&
            r.TargetType == type &&
            r.TargetId == targetId &&
            r.Status == ReportStatus.Open, ct);
        if (alreadyReported)
            throw new ArgumentException("You have already reported this. A moderator will review it.");

        db.ContentReports.Add(new ContentReport
        {
            ReporterId = currentUser.UserId,
            TargetType = type,
            TargetId = targetId,
            Reason = parsedReason,
            Details = text
        });
        await db.SaveChangesAsync(ct);
    }

    // =====================================================================
    //  Administrators: the moderation queue
    // =====================================================================

    public async Task<PagedResult<ReportDto>> GetReportsAsync(
        bool openOnly, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 5, 50);

        // Open reports: oldest first (work through the queue). Resolved: most recent first.
        IQueryable<ContentReport> query = db.ContentReports.AsNoTracking();
        query = openOnly
            ? query.Where(r => r.Status == ReportStatus.Open).OrderBy(r => r.CreatedAt)
            : query.Where(r => r.Status != ReportStatus.Open).OrderByDescending(r => r.ResolvedAt);

        var total = await query.CountAsync(ct);
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var postIds = rows.Where(r => r.TargetType == ReportTargetType.Post)
            .Select(r => r.TargetId).Distinct().ToList();
        var commentIds = rows.Where(r => r.TargetType == ReportTargetType.Comment)
            .Select(r => r.TargetId).Distinct().ToList();

        var posts = await db.Posts.AsNoTracking()
            .Where(p => postIds.Contains(p.Id))
            .Select(p => new { p.Id, p.AuthorId, p.Content, p.IsHidden })
            .ToDictionaryAsync(p => p.Id, ct);
        var comments = await db.Comments.AsNoTracking()
            .Where(c => commentIds.Contains(c.Id))
            .Select(c => new { c.Id, c.AuthorId, c.Content, c.IsHidden })
            .ToDictionaryAsync(c => c.Id, ct);

        var userIds = rows.Select(r => r.ReporterId)
            .Concat(posts.Values.Select(p => p.AuthorId))
            .Concat(comments.Values.Select(c => c.AuthorId))
            .Distinct().ToList();
        var names = await db.DomainUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        // How many open reports each reported item has (several reports = more urgent).
        var targetIds = rows.Select(r => r.TargetId).Distinct().ToList();
        var openCounts = (await db.ContentReports
                .Where(r => r.Status == ReportStatus.Open && targetIds.Contains(r.TargetId))
                .GroupBy(r => new { r.TargetType, r.TargetId })
                .Select(g => new { g.Key.TargetType, g.Key.TargetId, Count = g.Count() })
                .ToListAsync(ct))
            .ToDictionary(x => (x.TargetType, x.TargetId), x => x.Count);

        var items = rows.Select(r =>
        {
            var exists = false;
            var hidden = false;
            Guid? authorId = null;
            string? content = null;

            if (r.TargetType == ReportTargetType.Post && posts.TryGetValue(r.TargetId, out var post))
            {
                exists = true; hidden = post.IsHidden; authorId = post.AuthorId; content = post.Content;
            }
            else if (r.TargetType == ReportTargetType.Comment && comments.TryGetValue(r.TargetId, out var comment))
            {
                exists = true; hidden = comment.IsHidden; authorId = comment.AuthorId; content = comment.Content;
            }

            return new ReportDto(
                r.Id,
                r.TargetType.ToString(),
                r.TargetId,
                r.Reason.ToString(),
                r.Details,
                names.GetValueOrDefault(r.ReporterId, "Unknown user"),
                r.CreatedAt,
                r.Status.ToString(),
                r.Resolution,
                r.ResolvedAt,
                exists,
                hidden,
                authorId,
                authorId is null ? null : names.GetValueOrDefault(authorId.Value, "Unknown user"),
                content,
                openCounts.GetValueOrDefault((r.TargetType, r.TargetId)));
        }).ToList();

        return new PagedResult<ReportDto>(items, total, page, pageSize);
    }

    public Task<int> CountOpenReportsAsync(CancellationToken ct = default)
        => db.ContentReports.CountAsync(r => r.Status == ReportStatus.Open, ct);

    public async Task ResolveReportAsync(
        Guid reportId, ModerationAction action, Guid adminId, CancellationToken ct = default)
    {
        var report = await db.ContentReports.FirstOrDefaultAsync(r => r.Id == reportId, ct)
            ?? throw new KeyNotFoundException("Report not found.");
        var wasOpen = report.Status == ReportStatus.Open;
        var noun = report.TargetType == ReportTargetType.Post ? "post" : "comment";

        switch (action)
        {
            case ModerationAction.Dismiss:
                if (!wasOpen)
                    throw new ArgumentException("This report has already been handled.");
                await ResolveOpenReportsAsync(report.TargetType, [report.TargetId],
                    ReportStatus.Dismissed, "Dismissed by a moderator.", adminId, ct);
                break;

            case ModerationAction.Hide:
                {
                    var authorId = await SetHiddenAsync(report.TargetType, report.TargetId, true, ct);
                    await ResolveOpenReportsAsync(report.TargetType, [report.TargetId],
                        ReportStatus.ActionTaken, "Content hidden by a moderator.", adminId, ct);
                    await NotifyAuthorAsync(authorId,
                        $"A moderator hid one of your {noun}s because it did not follow the community guidelines.", ct);
                    break;
                }

            case ModerationAction.Restore:
                {
                    var authorId = await SetHiddenAsync(report.TargetType, report.TargetId, false, ct);
                    if (!wasOpen)
                    {
                        report.Resolution = "Content restored by a moderator.";
                        await db.SaveChangesAsync(ct);
                    }
                    await NotifyAuthorAsync(authorId, $"A moderator restored your {noun}.", ct);
                    break;
                }

            case ModerationAction.Delete:
                {
                    Guid authorId;
                    if (report.TargetType == ReportTargetType.Post)
                    {
                        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == report.TargetId, ct)
                            ?? throw new KeyNotFoundException("The content no longer exists.");
                        authorId = post.AuthorId;
                        await RemovePostAsync(post, "Content deleted by a moderator.", adminId, ct);
                    }
                    else
                    {
                        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == report.TargetId, ct)
                            ?? throw new KeyNotFoundException("The content no longer exists.");
                        authorId = comment.AuthorId;
                        await RemoveCommentAsync(comment, "Content deleted by a moderator.", adminId, ct);
                    }

                    if (!wasOpen)
                    {
                        report.Resolution = "Content deleted by a moderator.";
                        await db.SaveChangesAsync(ct);
                    }
                    await NotifyAuthorAsync(authorId,
                        $"A moderator deleted one of your {noun}s because it did not follow the community guidelines.", ct);
                    break;
                }
        }
    }

    // =====================================================================
    //  Helpers
    // =====================================================================

    private static string CleanContent(string? content, int maxLength, string label)
    {
        var text = content?.Trim();
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException($"{label} content cannot be empty.");
        if (text.Length > maxLength)
            throw new ArgumentException($"{label} content cannot exceed {maxLength} characters.");
        return text;
    }

    // Deleting a post also deletes its likes and comments, in one transaction.
    private async Task RemovePostAsync(Post post, string resolution, Guid? resolvedBy, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var commentIds = await db.Comments.Where(c => c.PostId == post.Id)
            .Select(c => c.Id).ToListAsync(ct);
        if (commentIds.Count > 0)
            await ResolveOpenReportsAsync(ReportTargetType.Comment, commentIds,
                ReportStatus.ActionTaken, "The post was deleted.", resolvedBy, ct);
        await ResolveOpenReportsAsync(ReportTargetType.Post, [post.Id],
            ReportStatus.ActionTaken, resolution, resolvedBy, ct);

        await db.Reactions.Where(r => r.PostId == post.Id).ExecuteDeleteAsync(ct);
        await db.Comments.Where(c => c.PostId == post.Id).ExecuteDeleteAsync(ct);
        db.Posts.Remove(post);
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
    }

    private async Task RemoveCommentAsync(Comment comment, string resolution, Guid? resolvedBy, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        await ResolveOpenReportsAsync(ReportTargetType.Comment, [comment.Id],
            ReportStatus.ActionTaken, resolution, resolvedBy, ct);
        db.Comments.Remove(comment);
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
    }

    // Closes every open report about the given items in one SQL statement.
    private Task<int> ResolveOpenReportsAsync(
        ReportTargetType type, List<Guid> ids, ReportStatus status,
        string resolution, Guid? resolvedBy, CancellationToken ct)
        => db.ContentReports
            .Where(r => r.TargetType == type && ids.Contains(r.TargetId) && r.Status == ReportStatus.Open)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.Status, status)
                .SetProperty(r => r.Resolution, resolution)
                .SetProperty(r => r.ResolvedAt, (DateTime?)DateTime.UtcNow)
                .SetProperty(r => r.ResolvedByUserId, resolvedBy), ct);

    // Returns the author's id so they can be notified.
    private async Task<Guid> SetHiddenAsync(ReportTargetType type, Guid id, bool hidden, CancellationToken ct)
    {
        if (type == ReportTargetType.Post)
        {
            var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == id, ct)
                ?? throw new KeyNotFoundException("The content no longer exists.");
            post.IsHidden = hidden;
            await db.SaveChangesAsync(ct);
            return post.AuthorId;
        }

        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new KeyNotFoundException("The content no longer exists.");
        comment.IsHidden = hidden;
        await db.SaveChangesAsync(ct);
        return comment.AuthorId;
    }

    private Task NotifyAuthorAsync(Guid authorId, string message, CancellationToken ct)
        => notifications.NotifyAsync(authorId, NotificationType.Moderation, message, null, ct);
}