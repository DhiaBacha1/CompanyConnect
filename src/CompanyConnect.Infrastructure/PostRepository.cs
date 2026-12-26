// PostRepository.cs
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public class PostRepository(AppDbContext db) : IPostRepository
{
    public async Task AddAsync(Post post, CancellationToken ct = default)
    {
        db.Posts.Add(post);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<PostDto>> GetFeedAsync(int page, int pageSize, CancellationToken ct = default)
        => await db.Posts.AsNoTracking()
            .Where(p => p.GroupId == null && !p.IsHidden)
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new PostDto(p.Id, p.AuthorId, p.Author!.DisplayName, p.Content, p.CreatedAt, p.GroupId, p.EditedAt))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PostDto>> GetGroupFeedAsync(Guid groupId, CancellationToken ct = default)
        => await db.Posts.AsNoTracking()
            .Where(p => p.GroupId == groupId && !p.IsHidden)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PostDto(p.Id, p.AuthorId, p.Author!.DisplayName, p.Content, p.CreatedAt, p.GroupId, p.EditedAt))
            .ToListAsync(ct);

    public Task<bool> IsGroupMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default)
        => db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == userId, ct);

    public Task<bool> CanAccessGroupAsync(Guid groupId, Guid userId, CancellationToken ct = default)
        => db.Groups.AnyAsync(g => g.Id == groupId &&
            (g.IsPublic || db.GroupMembers.Any(m => m.GroupId == groupId && m.UserId == userId)), ct);
}

public class CommentRepository(AppDbContext db, ICurrentUser currentUser) : ICommentRepository
{
    public Task<bool> PostExistsAsync(Guid postId, CancellationToken ct = default)
        => db.VisiblePosts(currentUser.UserId).AnyAsync(p => p.Id == postId, ct);

    public Task<Guid?> GetPostAuthorIdAsync(Guid postId, CancellationToken ct = default)
        => db.Posts.Where(p => p.Id == postId).Select(p => (Guid?)p.AuthorId).FirstOrDefaultAsync(ct);

    public Task<Guid?> GetPostGroupIdAsync(Guid postId, CancellationToken ct = default)
        => db.Posts.Where(p => p.Id == postId).Select(p => p.GroupId).FirstOrDefaultAsync(ct);

    public async Task AddAsync(Comment comment, CancellationToken ct = default)
    {
        db.Comments.Add(comment);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CommentDto>> GetByPostAsync(Guid postId, CancellationToken ct = default)
    {
        if (!await PostExistsAsync(postId, ct))
            return [];

        return await db.Comments.AsNoTracking()
            .Where(c => c.PostId == postId && !c.IsHidden)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new CommentDto(c.Id, c.PostId, c.AuthorId, c.Author!.DisplayName, c.Content, c.CreatedAt, c.EditedAt))
            .ToListAsync(ct);
    }
}

public class ReactionRepository(AppDbContext db) : IReactionRepository
{
    public Task<Guid?> GetPostAuthorIdAsync(Guid postId, CancellationToken ct = default)
        => db.Posts.Where(p => p.Id == postId).Select(p => (Guid?)p.AuthorId).FirstOrDefaultAsync(ct);

    public Task<Guid?> GetPostGroupIdAsync(Guid postId, CancellationToken ct = default)
        => db.Posts.Where(p => p.Id == postId).Select(p => p.GroupId).FirstOrDefaultAsync(ct);

    public async Task<ReactionSummaryDto> ToggleAsync(Guid postId, Guid userId, string type, CancellationToken ct = default)
    {
        if (!await db.VisiblePosts(userId).AnyAsync(p => p.Id == postId, ct))
            throw new KeyNotFoundException("Post not found.");

        var reaction = await db.Reactions.FirstOrDefaultAsync(
            r => r.PostId == postId && r.UserId == userId && r.Type == type, ct);

        if (reaction is null)
            db.Reactions.Add(new Reaction { PostId = postId, UserId = userId, Type = type });
        else
            db.Reactions.Remove(reaction);

        await db.SaveChangesAsync(ct);

        var count = await db.Reactions.CountAsync(r => r.PostId == postId && r.Type == type, ct);
        return new ReactionSummaryDto(postId, type, count, reaction is null);
    }
}
