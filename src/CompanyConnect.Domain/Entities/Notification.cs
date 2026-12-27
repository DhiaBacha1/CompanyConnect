using System.Text.Json.Serialization;

namespace CompanyConnect.Domain.Entities;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum NotificationType
{
    GroupInvitation,
    Comment,
    Reaction,
    Moderation,
    Mention,
    Event,
    Kudos
}

public class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public NotificationType Type { get; set; }
    public string Message { get; set; } = "";
    public string? Link { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
   
}
