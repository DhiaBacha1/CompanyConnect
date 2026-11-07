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