using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Recognition;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class KudosService(
    AppDbContext db,
    ICurrentUser currentUser,
    INotificationService notifications,
    TimeProvider clock) : IKudosService
{
    public async Task<PagedResult<KudosDto>> GetWallAsync(
        Guid? userId, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var query = db.Kudos.AsNoTracking();
        if (userId is not null)
            query = query.Where(k => k.RecipientId == userId);

        var total = await query.CountAsync(ct);
        var items = await Project(query
                .OrderByDescending(k => k.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize))
            .ToListAsync(ct);
        return new PagedResult<KudosDto>(items, total, page, pageSize);
    }

    public async Task<KudosSummaryDto> GetSummaryAsync(Guid userId, CancellationToken ct = default)
    {
        var counts = await db.Kudos
            .Where(k => k.RecipientId == userId)
            .GroupBy(k => k.Badge)
            .Select(g => new { Badge = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        return new KudosSummaryDto(
            counts.Sum(c => c.Count),
            counts.OrderByDescending(c => c.Count).ThenBy(c => c.Badge)
                .Select(c => new KudosBadgeCountDto(c.Badge, c.Count)).ToList());
    }

    public async Task<KudosDto> SendAsync(
        Guid recipientId, KudosBadge badge, string? message, CancellationToken ct = default)
    {
        var text = message?.Trim() ?? "";
        var senderId = currentUser.UserId;
        if (!Enum.IsDefined(badge))
            throw new ArgumentException("Choose a badge.");
        if (text.Length == 0)
            throw new ArgumentException("Say in a few words what you are thankful for.");
        if (text.Length > KudosRules.MaxMessageLength)
            throw new ArgumentException($"The message cannot exceed {KudosRules.MaxMessageLength} characters.");
        if (recipientId == senderId)
            throw new ArgumentException("Kudos are for your colleagues, not for yourself.");
        if (!await db.DomainUsers.AnyAsync(u => u.Id == recipientId, ct))
            throw new KeyNotFoundException("Choose a colleague.");

        var today = clock.GetUtcNow();
        if (await db.Users.AnyAsync(u => u.Id == recipientId && u.LockoutEnabled && u.LockoutEnd > today, ct))
            throw new ArgumentException("This colleague's account is no longer active.");

        var now = today.UtcDateTime;
        var since = now.AddDays(-1);
        if (await db.Kudos.CountAsync(k => k.SenderId == senderId && k.CreatedAt > since, ct) >= KudosRules.MaxPerDay)
            throw new ArgumentException($"You can send {KudosRules.MaxPerDay} kudos per day. Come back tomorrow!");

        var kudos = new Kudos
        {
            SenderId = senderId,
            RecipientId = recipientId,
            Badge = badge,
            Message = text,
            CreatedAt = now
        };
        db.Kudos.Add(kudos);
        await db.SaveChangesAsync(ct);

        await notifications.NotifyAsync(recipientId, NotificationType.Kudos,
            $"{currentUser.DisplayName} sent you kudos!", $"/kudos?user={recipientId}", ct);
        return await Project(db.Kudos.Where(k => k.Id == kudos.Id)).FirstAsync(ct);
    }

    public async Task DeleteAsync(Guid kudosId, bool asAdmin, CancellationToken ct = default)
    {
        var kudos = await db.Kudos.FirstOrDefaultAsync(k => k.Id == kudosId, ct)
            ?? throw new KeyNotFoundException("These kudos no longer exist.");
        if (!asAdmin && kudos.SenderId != currentUser.UserId && kudos.RecipientId != currentUser.UserId)
            throw new UnauthorizedAccessException("Only the sender or the recipient can remove these kudos.");
        db.Kudos.Remove(kudos);
        await db.SaveChangesAsync(ct);
    }

    private static IQueryable<KudosDto> Project(IQueryable<Kudos> query)
        => query.Select(k => new KudosDto(
            k.Id, k.SenderId, k.Sender!.DisplayName, k.RecipientId, k.Recipient!.DisplayName,
            k.Badge, k.Message, k.CreatedAt));
}
