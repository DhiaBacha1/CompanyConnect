namespace CompanyConnect.Domain.Entities;

public class UserAvatar
{
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public string ContentType { get; set; } = "";
    public byte[] Data { get; set; } = [];
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}