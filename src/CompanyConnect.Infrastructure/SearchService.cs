using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Community;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Groups;
using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Search;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class SearchService(
    AppDbContext db,
    ICurrentUser currentUser,
    ICommunityService community) : ISearchService
{
    private const int TopPeople = 6;
    private const int TopGroups = 6;
    private const int TopTags = 10;

    public async Task<SearchResultsDto> SearchAsync(
        string? query, int page, int pageSize, CancellationToken ct = default)
    {
        var search = SearchQuery.Parse(query);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        return new SearchResultsDto(
            search.Text,
            await community.SearchPeopleAsync(search.Name, 1, TopPeople, ct),
            await SearchGroupsAsync(search.Name, ct),
            await SearchTagsAsync(search.Name, ct),
            await SearchPostsAsync(search.Words, page, pageSize, ct));
    }

    // Private groups are listed too, as on the Groups page; their posts stay private.
    private async Task<PagedResult<GroupDto>> SearchGroupsAsync(string term, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var query = db.Groups.AsNoTracking()
            .Where(g => g.Name.Contains(term) || g.Description.Contains(term));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(g => g.Name.Contains(term))   // a match in the name comes first
            .ThenBy(g => g.Name)
            .Take(TopGroups)
            .Select(g => new GroupDto(
                g.Id,
                g.Name,
                g.Description,
                g.IsPublic,
                g.OwnerId,
                g.Owner!.DisplayName,
                db.GroupMembers.Count(m => m.GroupId == g.Id),
                db.GroupMembers.Any(m => m.GroupId == g.Id && m.UserId == userId),
                g.OwnerId == userId))
            .ToListAsync(ct);

        return new PagedResult<GroupDto>(items, total, 1, TopGroups);
    }

    // Counts only the posts the user may see, so a private group's hashtags do not leak.
    private async Task<IReadOnlyList<TagCountDto>> SearchTagsAsync(string term, CancellationToken ct)
    {
        var tag = term.ToLowerInvariant();   // hashtags are stored in lower case
        var rows = await (
                from t in db.PostTags.AsNoTracking()
                join p in db.VisiblePosts(currentUser.UserId) on t.PostId equals p.Id
                where t.Tag.Contains(tag)
                group t by t.Tag into g
                select new { Tag = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Tag)
            .Take(TopTags)
            .ToListAsync(ct);

        return rows.Select(r => new TagCountDto(r.Tag, r.Count)).ToList();
    }

    // A post matches when it contains every word, in any order, in its text or in the names of its documents.
    private async Task<PagedResult<PostDto>> SearchPostsAsync(
        IReadOnlyList<string> words, int page, int pageSize, CancellationToken ct)
    {
        var query = db.VisiblePosts(currentUser.UserId).AsNoTracking();
        foreach (var word in words)
            query = query.Where(p => p.Content.Contains(word)
                || db.PostDocuments.Any(d => d.PostId == p.Id && d.FileName.Contains(word)));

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
}
