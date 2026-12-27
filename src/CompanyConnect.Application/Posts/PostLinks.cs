namespace CompanyConnect.Application.Posts;

public static class PostLinks
{
    // Every post has its own page, whether it belongs to the feed or to a group.
    public static string For(Guid postId) => $"/posts/{postId}";
}
