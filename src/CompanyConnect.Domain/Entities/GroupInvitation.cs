namespace CompanyConnect.Domain.Entities;

public enum GroupInvitationStatus
{
    Pending,
    Accepted,
    Rejected
}

public class GroupInvitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }
    public Group? Group { get; set; }
    public Guid InvitedUserId { get; set; }
    public User? InvitedUser { get; set; }
    public Guid InvitedByUserId { get; set; }
    public User? InvitedByUser { get; set; }
    public GroupInvitationStatus Status { get; set; } = GroupInvitationStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RespondedAt { get; set; }
}
