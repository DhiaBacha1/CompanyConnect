using System.Text.Json.Serialization;

namespace CompanyConnect.Domain.Entities;

// An entry of the social calendar: open to everyone, or attached to a group.
public class SocialEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizerId { get; set; }
    public User? Organizer { get; set; }
    public Guid? GroupId { get; set; }
    public Group? Group { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Location { get; set; } = "";
    public DateTime StartsAt { get; set; }   // UTC
    public DateTime EndsAt { get; set; }     // UTC
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum EventResponse
{
    Going,
    Maybe,
    Declined
}

public class EventAttendee
{
    public Guid EventId { get; set; }
    public SocialEvent? Event { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public EventResponse Response { get; set; }
    public DateTime RespondedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReminderSentAt { get; set; }
}
