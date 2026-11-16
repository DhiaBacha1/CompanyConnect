using CompanyConnect.Application.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/notifications")]
public class NotificationsController(
    GetNotificationsHandler get,
    CountUnreadNotificationsHandler countUnread,
    MarkNotificationReadHandler markRead) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<NotificationDto>> Get(CancellationToken ct = default)
        => get.HandleAsync(ct);

    [HttpGet("unread-count")]
    public Task<int> GetUnreadCount(CancellationToken ct = default)
        => countUnread.HandleAsync(ct);

    [HttpPost("{notificationId:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid notificationId, CancellationToken ct)
    {
        try
        {
            await markRead.HandleAsync(notificationId, ct);
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }
}
