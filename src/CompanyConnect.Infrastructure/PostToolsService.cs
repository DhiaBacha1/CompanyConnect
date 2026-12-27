using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class PostToolsService(AppDbContext db, ICurrentUser currentUser, TimeProvider clock) : IPostToolsService
{
    private const int MaxPinned = 3;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<PostDto> GetPostAsync(Guid postId, CancellationToken ct = default)
        => await Project(db.VisiblePosts(currentUser.UserId).Where(p => p.Id == postId)).FirstOrDefaultAsync(ct)
            ?? throw NotFound();

    // The comments of a whole page of posts, in one query.
    public async Task<IReadOnlyList<CommentDto>> GetCommentsAsync(
        IReadOnlyCollection<Guid> postIds, CancellationToken ct = default)
    {
        var ids = postIds.Distinct().Take(100).ToList();
        var visible = db.VisiblePosts(currentUser.UserId).Where(p => ids.Contains(p.Id)).Select(p => p.Id);
        return await db.Comments.AsNoTracking()
            .Where(c => visible.Contains(c.PostId) && !c.IsHidden)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new CommentDto(
                c.Id, c.PostId, c.AuthorId, c.Author!.DisplayName, c.Content, c.CreatedAt, c.EditedAt))
            .ToListAsync(ct);
    }

    // =====================================================================
    //  Polls
    // =====================================================================

    public async Task AddPollAsync(Guid postId, NewPoll poll, CancellationToken ct = default)
    {
        db.PostPolls.Add(new PostPoll { PostId = postId, ClosesAt = Now.AddDays(poll.Days) });
        db.PollOptions.AddRange(poll.Options.Select((text, position) => new PollOption
        {
            PostId = postId,
            Position = position,
            Text = text
        }));
        await db.SaveChangesAsync(ct);
    }

    // Voting again changes the vote, until the poll closes.
    public async Task<PollDto> VoteAsync(Guid postId, Guid optionId, CancellationToken ct = default)
    {
        var userId = currentUser.UserId;
        await EnsureVisibleAsync(postId, ct);
        var poll = await db.PostPolls.AsNoTracking().FirstOrDefaultAsync(p => p.PostId == postId, ct)
            ?? throw new KeyNotFoundException("This post has no poll.");
        if (poll.ClosesAt <= Now)
            throw new ArgumentException("This poll is closed.");
        if (!await db.PollOptions.AnyAsync(o => o.Id == optionId && o.PostId == postId, ct))
            throw new ArgumentException("This option does not belong to the poll.");

        var vote = await db.PollVotes.FirstOrDefaultAsync(v => v.PostId == postId && v.UserId == userId, ct);
        if (vote is null)
        {
            db.PollVotes.Add(new PollVote { PostId = postId, UserId = userId, OptionId = optionId, VotedAt = Now });
        }
        else
        {
            vote.OptionId = optionId;
            vote.VotedAt = Now;
        }
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ArgumentException("Your vote was already being saved. Please try again.");
        }
        return (await db.LoadPollsAsync([postId], userId, Now, ct))[postId];
    }

    // =====================================================================
    //  Bookmarks
    // =====================================================================

    public async Task SetSavedAsync(Guid postId, bool saved, CancellationToken ct = default)
    {
        var userId = currentUser.UserId;
        if (!saved)
        {
            // Always allowed, even if the post is no longer visible.
            await db.SavedPosts.Where(s => s.UserId == userId && s.PostId == postId).ExecuteDeleteAsync(ct);
            return;
        }

        await EnsureVisibleAsync(postId, ct);
        if (await db.SavedPosts.AnyAsync(s => s.UserId == userId && s.PostId == postId, ct))
            return;
        db.SavedPosts.Add(new SavedPost { UserId = userId, PostId = postId, SavedAt = Now });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Double click: the other request saved it. If not (the post was just deleted), say so.
            if (!await db.SavedPosts.AsNoTracking().AnyAsync(s => s.UserId == userId && s.PostId == postId, ct))
                throw NotFound();
        }
    }

    public async Task<PagedResult<PostDto>> GetSavedAsync(int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var userId = currentUser.UserId;
        var saved = db.SavedPosts.Where(s => s.UserId == userId)
            .Join(db.VisiblePosts(userId), s => s.PostId, p => p.Id, (s, p) => new { s.SavedAt, Post = p });

        var total = await saved.CountAsync(ct);
        var items = await Project(saved
                .OrderByDescending(x => x.SavedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => x.Post))
            .ToListAsync(ct);
        return new PagedResult<PostDto>(items, total, page, pageSize);
    }

    // =====================================================================
    //  Announcements
    // =====================================================================

    public async Task<IReadOnlyList<PostDto>> GetPinnedAsync(CancellationToken ct = default)
        => await Project(db.Posts
                .Where(p => p.GroupId == null && !p.IsHidden && p.PinnedAt != null)
                .OrderByDescending(p => p.PinnedAt))
            .ToListAsync(ct);

    public async Task SetPinnedAsync(Guid postId, bool pinned, CancellationToken ct = default)
    {
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == postId && !p.IsHidden, ct) ?? throw NotFound();
        if (pinned && post.GroupId is not null)
            throw new ArgumentException("Only posts of the main feed can be announcements.");
        if (pinned && post.PinnedAt is null &&
            await db.Posts.CountAsync(p => p.PinnedAt != null && !p.IsHidden, ct) >= MaxPinned)
            throw new ArgumentException($"There are already {MaxPinned} announcements. Unpin one first.");

        post.PinnedAt = pinned ? post.PinnedAt ?? Now : null;
        await db.SaveChangesAsync(ct);
    }

    // =====================================================================
    //  Helpers
    // =====================================================================

    private async Task EnsureVisibleAsync(Guid postId, CancellationToken ct)
    {
        if (!await db.VisiblePosts(currentUser.UserId).AnyAsync(p => p.Id == postId, ct))
            throw NotFound();
    }

    private static KeyNotFoundException NotFound() => new("Post not found.");

    private static IQueryable<PostDto> Project(IQueryable<Post> posts)
        => posts.AsNoTracking().Select(p => new PostDto(
            p.Id, p.AuthorId, p.Author!.DisplayName, p.Content, p.CreatedAt, p.GroupId, p.EditedAt));
}

internal static class PollQueries
{
    // Results stay hidden until the user has voted, so that nobody is influenced. The author always sees them.
    public static async Task<Dictionary<Guid, PollDto>> LoadPollsAsync(
        this AppDbContext db, List<Guid> postIds, Guid userId, DateTime now, CancellationToken ct)
    {
        var polls = await db.PostPolls.AsNoTracking()
            .Where(p => postIds.Contains(p.PostId))
            .Select(p => new { p.PostId, p.ClosesAt, p.Post!.AuthorId })
            .ToListAsync(ct);
        if (polls.Count == 0)
            return [];

        var ids = polls.Select(p => p.PostId).ToList();
        var options = await db.PollOptions.AsNoTracking()
            .Where(o => ids.Contains(o.PostId)).OrderBy(o => o.Position).ToListAsync(ct);
        var votes = await db.PollVotes.Where(v => ids.Contains(v.PostId))
            .GroupBy(v => v.OptionId)
            .Select(g => new { OptionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.OptionId, x => x.Count, ct);
        var mine = await db.PollVotes.Where(v => ids.Contains(v.PostId) && v.UserId == userId)
            .ToDictionaryAsync(v => v.PostId, v => v.OptionId, ct);

        return polls.ToDictionary(p => p.PostId, p =>
        {
            var closed = p.ClosesAt <= now;
            var showResults = closed || mine.ContainsKey(p.PostId) || p.AuthorId == userId;
            var own = options.Where(o => o.PostId == p.PostId).ToList();
            return new PollDto(
                own.Select(o => new PollOptionDto(
                    o.Id, o.Text, showResults ? votes.GetValueOrDefault(o.Id) : null)).ToList(),
                own.Sum(o => votes.GetValueOrDefault(o.Id)),
                mine.TryGetValue(p.PostId, out var vote) ? vote : null,
                p.ClosesAt,
                closed);
        });
    }
}
