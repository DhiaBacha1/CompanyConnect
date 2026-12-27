using CompanyConnect.Application.Chat;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

// Who has the site open right now. Kept in memory: it only knows the people connected to this instance.
public sealed class PresenceTracker : IPresence
{
    private readonly Lock gate = new();
    private readonly Dictionary<Guid, int> connections = [];

    public bool IsOnline(Guid userId)
    {
        lock (gate) return connections.ContainsKey(userId);
    }

    // True for the first open tab.
    public bool Connect(Guid userId)
    {
        lock (gate)
        {
            connections[userId] = connections.GetValueOrDefault(userId) + 1;
            return connections[userId] == 1;
        }
    }

    // True when the last tab closes.
    public bool Disconnect(Guid userId)
    {
        lock (gate)
        {
            if (!connections.TryGetValue(userId, out var count)) return false;
            if (count > 1)
            {
                connections[userId] = count - 1;
                return false;
            }
            return connections.Remove(userId);
        }
    }
}

// One live connection per open page, for the notifications and the private messages.
[Authorize]
public sealed class NotificationsHub(PresenceTracker presence, AppDbContext db) : Hub
{
    public override async Task OnConnectedAsync()
    {
        if (UserId is { } userId && presence.Connect(userId))
            await TellPartnersAsync(userId, online: true);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (UserId is { } userId && presence.Disconnect(userId))
            await TellPartnersAsync(userId, online: false);
        await base.OnDisconnectedAsync(exception);
    }

    // Called by the page while the user is typing.
    public async Task Typing(Guid conversationId)
    {
        if (UserId is not { } userId) return;
        var members = await db.ConversationMembers
            .Where(m => m.ConversationId == conversationId).Select(m => m.UserId).ToListAsync();
        if (!members.Remove(userId)) return;   // not a member: say nothing
        await Clients.Users(members.Select(id => id.ToString())).SendAsync("ChatTyping", conversationId, userId);
    }

    private Guid? UserId => Guid.TryParse(Context.UserIdentifier, out var id) ? id : null;

    // Only the people who already talk with this user learn that they are online.
    private async Task TellPartnersAsync(Guid userId, bool online)
    {
        var partners = await db.ConversationMembers
            .Where(m => m.UserId != userId && db.ConversationMembers
                .Any(x => x.ConversationId == m.ConversationId && x.UserId == userId))
            .Select(m => m.UserId)
            .Distinct()
            .ToListAsync();
        await Clients.Users(partners.Select(id => id.ToString())).SendAsync("PresenceChanged", userId, online);
    }
}

public sealed class SignalRChatPublisher(IHubContext<NotificationsHub> hub) : IChatPublisher
{
    public Task MessageAsync(IEnumerable<Guid> userIds, ChatMessageDto message, bool isNew, CancellationToken ct = default)
        => To(userIds).SendAsync("ChatMessage", message, isNew, ct);

    public Task ReadAsync(
        IEnumerable<Guid> userIds, Guid conversationId, Guid readerId, DateTime readAt, CancellationToken ct = default)
        => To(userIds).SendAsync("ChatRead", conversationId, readerId, readAt, ct);

    private IClientProxy To(IEnumerable<Guid> userIds) => hub.Clients.Users(userIds.Select(id => id.ToString()));
}
