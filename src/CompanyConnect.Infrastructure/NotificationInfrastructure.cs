using CompanyConnect.Application.Notifications;
using CompanyConnect.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

[Authorize]
public class NotificationsHub : Hub;

public class NotificationRepository(AppDbContext db) : INotificationRepository
{
    public async Task AddAsync(Notification notification, CancellationToken ct = default)
    {
        db.Notifications.Add(notification);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetForUserAsync(
        Guid userId, CancellationToken ct = default)
        => await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(100)
            .Select(n => new NotificationDto(n.Id, n.Type, n.Message, n.Link, n.IsRead, n.CreatedAt))
            .ToListAsync(ct);

    public Task<int> CountUnreadAsync(Guid userId, CancellationToken ct = default)
        => db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, ct);

    public async Task<bool> MarkAsReadAsync(Guid notificationId, Guid userId, CancellationToken ct = default)
    {
        var notification = await db.Notifications.FirstOrDefaultAsync(
            n => n.Id == notificationId && n.UserId == userId, ct);
        if (notification is null) return false;
        notification.IsRead = true;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public class NotificationService(
    INotificationRepository notifications,
    INotificationPublisher publisher) : INotificationService
{
    public async Task NotifyAsync(Guid userId, NotificationType type, string message,
        string? link = null, CancellationToken ct = default)
    {
        var notification = new Notification
        {
            UserId = userId,
            Type = type,
            Message = message,
            Link = link
        };
        await notifications.AddAsync(notification, ct);
        await publisher.PublishAsync(notification, ct);
    }
}

public class SignalRNotificationPublisher(IHubContext<NotificationsHub> hub) : INotificationPublisher
{
    public Task PublishAsync(Notification notification, CancellationToken ct = default)
        => hub.Clients.User(notification.UserId.ToString()).SendAsync(
            "NotificationReceived",
            new NotificationDto(notification.Id, notification.Type, notification.Message,
                notification.Link, notification.IsRead, notification.CreatedAt), ct);
}
