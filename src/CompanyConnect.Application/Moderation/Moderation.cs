using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Posts;

namespace CompanyConnect.Application.Moderation;

public enum ModerationAction
{
    Dismiss,
    Hide,
    Delete,
    Restore
}

public record ReportDto(
    Guid Id,
    string TargetType,
    Guid TargetId,
    string Reason,
    string Details,
    string ReporterName,
    DateTime CreatedAt,
    string Status,
    string? Resolution,
    DateTime? ResolvedAt,
    bool TargetExists,
    bool TargetHidden,
    Guid? TargetAuthorId,
    string? TargetAuthorName,
    string? TargetContent,
    int OpenReports);

public interface IModerationService
{
    // ---- Members: manage their own content, report other people's ----
    Task<PostDto> EditPostAsync(Guid postId, string content, CancellationToken ct = default);
    Task DeletePostAsync(Guid postId, CancellationToken ct = default);
    Task<CommentDto> EditCommentAsync(Guid commentId, string content, CancellationToken ct = default);
    Task DeleteCommentAsync(Guid commentId, CancellationToken ct = default);
    Task ReportAsync(string targetType, Guid targetId, string reason, string? details, CancellationToken ct = default);

    // ---- Administrators: the moderation queue ----
    Task<PagedResult<ReportDto>> GetReportsAsync(bool openOnly, int page, int pageSize, CancellationToken ct = default);
    Task<int> CountOpenReportsAsync(CancellationToken ct = default);
    Task ResolveReportAsync(Guid reportId, ModerationAction action, Guid adminId, CancellationToken ct = default);
}