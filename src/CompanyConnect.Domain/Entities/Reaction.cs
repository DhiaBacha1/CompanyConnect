namespace CompanyConnect.Domain.Entities;

public class Reaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PostId { get; set; }
    public Post? Post { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public string Type { get; set; } = "Like";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
