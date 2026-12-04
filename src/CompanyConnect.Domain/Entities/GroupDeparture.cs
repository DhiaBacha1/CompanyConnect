namespace CompanyConnect.Domain.Entities;

public enum GroupDepartureReason
{
    Left = 0,
    Removed = 1
}

// Written when someone leaves a group or is removed from it (the membership row itself is deleted).
public class GroupDeparture
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }
    public Group? Group { get; set; }
    public Guid UserId { get; set; }
    public DateTime MemberSince { get; set; }
    public DateTime LeftAt { get; set; } = DateTime.UtcNow;
    public GroupDepartureReason Reason { get; set; }
}