namespace CompanyConnect.Domain.Entities;

public enum ActivityType
{
    Login = 0,
    Register = 1
}

// One row per "user was here" event. Used for active-user analytics.
public class ActivityEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public ActivityType Type { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}