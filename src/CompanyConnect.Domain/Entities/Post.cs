namespace CompanyConnect.Domain.Entities;

public class Post
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AuthorId { get; set; }
    public User? Author { get; set; }
    public Guid? GroupId { get; set; }
    public Group? Group { get; set; }
    public string Content { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EditedAt { get; set; }
    public DateTime? PinnedAt { get; set; }   // announcement at the top of the feed (administrators)
    public bool IsHidden { get; set; }   // hidden by a moderator (reversible)
}