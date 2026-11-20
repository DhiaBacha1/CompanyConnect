namespace CompanyConnect.Domain.Entities;

public enum ReportTargetType
{
    Post = 0,
    Comment = 1
}

public enum ReportReason
{
    Spam = 0,
    Harassment = 1,
    Inappropriate = 2,
    Misinformation = 3,
    Other = 4
}

public enum ReportStatus
{
    Open = 0,
    Dismissed = 1,
    ActionTaken = 2
}

// A member's report about a post or a comment.
// No foreign keys on purpose: a report must survive even if the reported content is deleted.
public class ContentReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReporterId { get; set; }
    public ReportTargetType TargetType { get; set; }
    public Guid TargetId { get; set; }
    public ReportReason Reason { get; set; }
    public string Details { get; set; } = "";
    public ReportStatus Status { get; set; } = ReportStatus.Open;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
    public Guid? ResolvedByUserId { get; set; }
    public string? Resolution { get; set; }
}