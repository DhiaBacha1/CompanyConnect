using CompanyConnect.Domain.Entities;
using CompanyConnect.Application.Posts;

namespace CompanyConnect.Application.Notifications;

public record NotificationDto(Guid Id, NotificationType Type, string Message, string? Link, bool IsRead, DateTime CreatedAt);

public interface INotificationRepository
{
    Task AddAsync(Notification notification, CancellationToken ct = default);
    Task<IReadOnlyList<NotificationDto>> GetForUserAsync(Guid userId, CancellationToken ct = default);
    Task<int> CountUnreadAsync(Guid userId, CancellationToken ct = default);
    Task<bool> MarkAsReadAsync(Guid notificationId, Guid userId, CancellationToken ct = default);
}

public class CountUnreadNotificationsHandler(
    INotificationRepository notifications, ICurrentUser currentUser)
{
    public Task<int> HandleAsync(CancellationToken ct = default)
        => notifications.CountUnreadAsync(currentUser.UserId, ct);
}

public interface INotificationPublisher
{
    Task PublishAsync(Notification notification, CancellationToken ct = default);
}

public interface INotificationService
{
    Task NotifyAsync(Guid userId, NotificationType type, string message,
        string? link = null, CancellationToken ct = default);
}

public class GetNotificationsHandler(INotificationRepository notifications, ICurrentUser currentUser)
{
    public Task<IReadOnlyList<NotificationDto>> HandleAsync(CancellationToken ct = default)
        => notifications.GetForUserAsync(currentUser.UserId, ct);
}

public class MarkNotificationReadHandler(INotificationRepository notifications, ICurrentUser currentUser)
{
    public async Task HandleAsync(Guid notificationId, CancellationToken ct = default)
    {
        if (notificationId == Guid.Empty)
            throw new ArgumentException("Notification ID is required.");
        if (!await notifications.MarkAsReadAsync(notificationId, currentUser.UserId, ct))
            throw new KeyNotFoundException("Notification not found.");
    }
}
