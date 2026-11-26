using CompanyConnect.Application.Admin;

namespace CompanyConnect.Application.Community;

public record PersonDto(Guid Id, string DisplayName, string Email, string Department, string JobTitle);

public record PendingInvitationDto(Guid Id, Guid UserId, string DisplayName, string Email, DateTime CreatedAt);

public interface ICommunityService
{
    // People directory and the "invite" picker.
    Task<PagedResult<PersonDto>> SearchPeopleAsync(
        string? search, int page, int pageSize, CancellationToken ct = default);

    // Group management (owner only, except leaving).
    Task<IReadOnlyList<PendingInvitationDto>> GetPendingInvitationsAsync(Guid groupId, CancellationToken ct = default);
    Task CancelInvitationAsync(Guid groupId, Guid invitationId, CancellationToken ct = default);
    Task RemoveMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default);
    Task LeaveGroupAsync(Guid groupId, CancellationToken ct = default);

    // Notifications.
    Task MarkAllNotificationsReadAsync(CancellationToken ct = default);
}