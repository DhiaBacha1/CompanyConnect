namespace CompanyConnect.Application.Posts;

public static class PostLinks
{
    // The page that shows a post: its group when it has one, otherwise the main feed.
    public static string For(Guid postId, Guid? groupId)
        => groupId is null ? $"/feed#post-{postId}" : $"/groups/{groupId}";
}
