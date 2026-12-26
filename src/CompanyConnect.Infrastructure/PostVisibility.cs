using CompanyConnect.Domain.Entities;

namespace CompanyConnect.Infrastructure;

// The single rule that decides which posts a user may see (and therefore comment on, react to or report):
// not hidden by a moderator, and either in the main feed, in a public group, or in a group they belong to.
public static class PostVisibility
{
    public static IQueryable<Post> VisiblePosts(this AppDbContext db, Guid userId)
        => db.Posts.Where(p => !p.IsHidden && (
            p.GroupId == null ||
            db.Groups.Any(g => g.Id == p.GroupId && g.IsPublic) ||
            db.GroupMembers.Any(m => m.GroupId == p.GroupId && m.UserId == userId)));
}
