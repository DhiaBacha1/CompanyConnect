namespace CompanyConnect.Domain.Entities;

// "@Name" typed in a post.
public class PostMention
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PostId { get; set; }
    public Post? Post { get; set; }
    public Guid MentionedUserId { get; set; }
    public string Label { get; set; } = "";   // the text that follows "@", as typed
}

// "@Name" typed in a comment.
public class CommentMention
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CommentId { get; set; }
    public Comment? Comment { get; set; }
    public Guid MentionedUserId { get; set; }
    public string Label { get; set; } = "";
}

// "#tag" typed in a post. One row per post and tag (the tag is stored in lower case).
public class PostTag
{
    public Guid PostId { get; set; }
    public Post? Post { get; set; }
    public string Tag { get; set; } = "";
}