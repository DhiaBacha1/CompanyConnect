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
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new PostDto(p.Id, p.AuthorId, p.Author!.DisplayName, p.Content, p.CreatedAt))
            .ToListAsync(ct);
}

public class CommentRepository(AppDbContext db) : ICommentRepository
{
    public Task<bool> PostExistsAsync(Guid postId, CancellationToken ct = default)
        => db.Posts.AnyAsync(p => p.Id == postId, ct);

    public async Task AddAsync(Comment comment, CancellationToken ct = default)
    {
        db.Comments.Add(comment);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CommentDto>> GetByPostAsync(Guid postId, CancellationToken ct = default)
        => await db.Comments.AsNoTracking()
            .Where(c => c.PostId == postId)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new CommentDto(c.Id, c.PostId, c.AuthorId, c.Author!.DisplayName, c.Content, c.CreatedAt))
            .ToListAsync(ct);
}

public class ReactionRepository(AppDbContext db) : IReactionRepository
{
    public async Task<ReactionSummaryDto> ToggleAsync(Guid postId, Guid userId, string type, CancellationToken ct = default)
    {
        if (!await db.Posts.AnyAsync(p => p.Id == postId, ct))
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
