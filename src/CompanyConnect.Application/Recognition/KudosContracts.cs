using CompanyConnect.Application.Admin;
using CompanyConnect.Domain.Entities;

namespace CompanyConnect.Application.Recognition;

public record KudosDto(
    Guid Id, Guid SenderId, string SenderName, Guid RecipientId, string RecipientName,
    KudosBadge Badge, string Message, DateTime CreatedAt);

public record KudosBadgeCountDto(KudosBadge Badge, int Count);
public record KudosSummaryDto(int Total, IReadOnlyList<KudosBadgeCountDto> Badges);

public interface IKudosService
{
    // userId: only the kudos that this person received.
    Task<PagedResult<KudosDto>> GetWallAsync(Guid? userId, int page, int pageSize, CancellationToken ct = default);
    Task<KudosSummaryDto> GetSummaryAsync(Guid userId, CancellationToken ct = default);
    Task<KudosDto> SendAsync(Guid recipientId, KudosBadge badge, string? message, CancellationToken ct = default);
    Task DeleteAsync(Guid kudosId, bool asAdmin, CancellationToken ct = default);
}

public static class KudosRules
{
    public const int MaxMessageLength = 280;
    public const int MaxPerDay = 10;   // keeps a thank-you meaningful
}
