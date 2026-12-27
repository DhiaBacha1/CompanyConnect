namespace CompanyConnect.Domain.Entities;

// A post can carry one poll: the text of the post is the question.
public class PostPoll
{
    public Guid PostId { get; set; }
    public Post? Post { get; set; }
    public DateTime ClosesAt { get; set; }
}

public class PollOption
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PostId { get; set; }
    public PostPoll? Poll { get; set; }
    public int Position { get; set; }
    public string Text { get; set; } = "";
}

public class PollVote
{
    public Guid PostId { get; set; }
    public PostPoll? Poll { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public Guid OptionId { get; set; }   // no foreign key: SQL Server refuses a second cascade path
    public DateTime VotedAt { get; set; } = DateTime.UtcNow;
}

// A bookmark, visible only to the person who saved the post.
public class SavedPost
{
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public Guid PostId { get; set; }
    public Post? Post { get; set; }
    public DateTime SavedAt { get; set; } = DateTime.UtcNow;
}
