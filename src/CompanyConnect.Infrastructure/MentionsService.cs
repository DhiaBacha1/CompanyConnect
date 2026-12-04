using System.Text.RegularExpressions;
using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class MentionService(
    AppDbContext db,
    ICurrentUser currentUser,
    INotificationService notifications) : IMentionService
{
    private const int MaxTagsPerPost = 10;
    private const int MaxMentionsPerText = 10;

    // "#tag": at the start of a word, 2 to 50 letters / digits / underscores.
    private static readonly Regex TagPattern = new(
        @"(?<![\p{L}\p{N}_#&])#(?<tag>[\p{L}\p{N}_]{2,50})(?![\p{L}\p{N}_])",
        RegexOptions.Compiled);

    // "@Name": at the start of a word, followed by up to 4 words (display names contain spaces).
    private static readonly Regex MentionPattern = new(
        @"(?<![\p{L}\p{N}_@.])@(?<name>[\p{L}\p{N}_.'\-]+(?:[ \u00A0][\p{L}\p{N}_.'\-]+){0,3})",
        RegexOptions.Compiled);

    // =====================================================================
    //  Indexing
    // =====================================================================

    public async Task SyncPostAsync(Guid postId, CancellationToken ct = default)
    {
        var post = await db.Posts.AsNoTracking()
            .Where(p => p.Id == postId)
            .Select(p => new { p.AuthorId, p.GroupId, p.Content })
            .FirstOrDefaultAsync(ct);
        if (post is null)
            return;

        // ---- hashtags: only the difference is written ----
        var tags = ExtractTags(post.Content);
        var existingTags = await db.PostTags.Where(t => t.PostId == postId).ToListAsync(ct);
        db.PostTags.RemoveRange(existingTags.Where(t => !tags.Contains(t.Tag)));
        var have = existingTags.Select(t => t.Tag).ToHashSet();
        db.PostTags.AddRange(tags
            .Where(t => !have.Contains(t))
            .Select(t => new PostTag { PostId = postId, Tag = t }));

        // ---- mentions ----
        var found = await ResolveMentionsAsync(post.Content, ct);
        var previous = await db.PostMentions.Where(m => m.PostId == postId).ToListAsync(ct);
        var alreadyNotified = previous.Select(m => m.MentionedUserId).ToHashSet();
        db.PostMentions.RemoveRange(previous);
        db.PostMentions.AddRange(found.Select(m => new PostMention
        {
            PostId = postId,
            MentionedUserId = m.UserId,
            Label = m.Label
        }));

        await db.SaveChangesAsync(ct);

        await NotifyAsync(
            post.AuthorId,
            post.GroupId,
            found.Select(m => m.UserId).Where(id => !alreadyNotified.Contains(id)).Distinct().ToList(),
            "post",
            post.GroupId is null ? $"/feed#post-{postId}" : $"/groups/{post.GroupId}",
            ct);
    }

    public async Task SyncCommentAsync(Guid commentId, CancellationToken ct = default)
    {
        var comment = await db.Comments.AsNoTracking()
            .Where(c => c.Id == commentId)
            .Select(c => new
            {
                c.AuthorId,
                c.PostId,
                c.Content,
                GroupId = db.Posts.Where(p => p.Id == c.PostId).Select(p => p.GroupId).FirstOrDefault()
            })
            .FirstOrDefaultAsync(ct);
        if (comment is null)
            return;

        var found = await ResolveMentionsAsync(comment.Content, ct);
        var previous = await db.CommentMentions.Where(m => m.CommentId == commentId).ToListAsync(ct);
        var alreadyNotified = previous.Select(m => m.MentionedUserId).ToHashSet();
        db.CommentMentions.RemoveRange(previous);
        db.CommentMentions.AddRange(found.Select(m => new CommentMention
        {
            CommentId = commentId,
            MentionedUserId = m.UserId,
            Label = m.Label
        }));

        await db.SaveChangesAsync(ct);

        await NotifyAsync(
            comment.AuthorId,
            comment.GroupId,
            found.Select(m => m.UserId).Where(id => !alreadyNotified.Contains(id)).Distinct().ToList(),
            "comment",
            comment.GroupId is null ? $"/feed#post-{comment.PostId}" : $"/groups/{comment.GroupId}",
            ct);
    }

    // =====================================================================
    //  Trending hashtags and the posts of one hashtag
    // =====================================================================

    public async Task<IReadOnlyList<TagCountDto>> GetTrendingTagsAsync(
        int days, int take, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 90);
        take = Math.Clamp(take, 1, 20);
        var since = DateTime.UtcNow.AddDays(-days);

        var rows = await (
                from t in db.PostTags.AsNoTracking()
                join p in VisiblePosts() on t.PostId equals p.Id
                where p.CreatedAt >= since
                group t by t.Tag into g
                select new { Tag = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Tag)
            .Take(take)
            .ToListAsync(ct);

        return rows.Select(r => new TagCountDto(r.Tag, r.Count)).ToList();
    }

    public async Task<PagedResult<PostDto>> GetPostsByTagAsync(
        string tag, int page, int pageSize, CancellationToken ct = default)
    {
        var normalized = (tag ?? "").Trim().TrimStart('#').ToLowerInvariant();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = VisiblePosts()
            .Where(p => db.PostTags.Any(t => t.PostId == p.Id && t.Tag == normalized));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new PostDto(
                p.Id, p.AuthorId, p.Author!.DisplayName, p.Content, p.CreatedAt, p.GroupId, p.EditedAt))
            .ToListAsync(ct);

        return new PagedResult<PostDto>(items, total, page, pageSize);
    }

    // =====================================================================
    //  Helpers
    // =====================================================================

    // Posts the current user is allowed to see: not hidden, and either in the feed,
    // in a public group, or in a group the user belongs to.
    private IQueryable<Post> VisiblePosts()
    {
        var userId = currentUser.UserId;
        return db.Posts.AsNoTracking().Where(p => !p.IsHidden && (
            p.GroupId == null ||
            db.Groups.Any(g => g.Id == p.GroupId && g.IsPublic) ||
            db.GroupMembers.Any(m => m.GroupId == p.GroupId && m.UserId == userId)));
    }

    private static HashSet<string> ExtractTags(string? text)
        => TagPattern.Matches(text ?? "")
            .Select(m => m.Groups["tag"].Value)
            .Where(tag => tag.Any(char.IsLetter))   // "#123" is not a hashtag
            .Select(tag => tag.ToLowerInvariant())
            .Take(MaxTagsPerPost)
            .ToHashSet();

    private async Task<List<(Guid UserId, string Label)>> ResolveMentionsAsync(string? text, CancellationToken ct)
    {
        var result = new List<(Guid UserId, string Label)>();
        var cache = new Dictionary<string, List<(Guid Id, string Name)>>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in MentionPattern.Matches(text ?? "").Take(MaxMentionsPerText))
        {
            var words = match.Groups["name"].Value
                .Split([' ', '\u00A0'], StringSplitOptions.RemoveEmptyEntries)
                .Select(w => w.TrimEnd('.', '\'', '-'))
                .Where(w => w.Length > 0)
                .ToArray();
            if (words.Length == 0)
                continue;

            // Candidates: users whose name starts with the first word.
            var first = words[0];
            if (!cache.TryGetValue(first, out var candidates))
            {
                var rows = await db.DomainUsers.AsNoTracking()
                    .Where(u => u.DisplayName.StartsWith(first))
                    .OrderBy(u => u.DisplayName)
                    .Select(u => new { u.Id, u.DisplayName })
                    .Take(20)
                    .ToListAsync(ct);
                candidates = rows.Select(u => (u.Id, u.DisplayName)).ToList();
                cache[first] = candidates;
            }

            // Longest name first: "@Ann Lee" must not be read as "@Ann".
            for (var n = words.Length; n >= 1; n--)
            {
                var label = string.Join(' ', words.Take(n));
                var user = candidates.FirstOrDefault(c =>
                    string.Equals(c.Name, label, StringComparison.OrdinalIgnoreCase));
                if (user.Id == Guid.Empty)
                    continue;

                if (!result.Any(r => string.Equals(r.Label, label, StringComparison.OrdinalIgnoreCase)))
                    result.Add((user.Id, label));
                break;
            }
        }

        return result;
    }

    private async Task NotifyAsync(
        Guid authorId, Guid? groupId, List<Guid> userIds, string kind, string link, CancellationToken ct)
    {
        userIds = userIds.Where(id => id != authorId).ToList();   // nobody is notified of their own mention
        if (userIds.Count == 0)
            return;

        var authorName = await db.DomainUsers.AsNoTracking()
            .Where(u => u.Id == authorId)
            .Select(u => u.DisplayName)
            .FirstOrDefaultAsync(ct) ?? "Someone";

        foreach (var userId in userIds)
        {
            if (!await CanSeeAsync(userId, groupId, ct))
                continue;

            await notifications.NotifyAsync(
                userId, NotificationType.Mention, $"{authorName} mentioned you in a {kind}.", link, ct);
        }
    }

    private async Task<bool> CanSeeAsync(Guid userId, Guid? groupId, CancellationToken ct)
    {
        if (groupId is null)
            return true;

        return await db.Groups.AnyAsync(g => g.Id == groupId && (g.IsPublic || g.OwnerId == userId), ct)
            || await db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == userId, ct);
    }
}