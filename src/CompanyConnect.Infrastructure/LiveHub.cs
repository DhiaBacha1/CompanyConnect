using CompanyConnect.Application.Chat;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CompanyConnect.Infrastructure;

// Who has the site open right now. Kept in memory: it only knows the people connected to this instance.
public sealed class PresenceTracker : IPresence, ILiveSessions
{
    private readonly Lock gate = new();
    private readonly Dictionary<Guid, Dictionary<string, Action>> people = [];   // connection id -> how to close it

    public bool IsOnline(Guid userId)
    {
        lock (gate) return people.ContainsKey(userId);
    }

    // True for the first open tab.
    public bool Connect(Guid userId, string connectionId, Action close)
    {
        lock (gate)
        {
            if (!people.TryGetValue(userId, out var connections))
                people[userId] = connections = [];
            connections[connectionId] = close;
            return connections.Count == 1;
        }
    }

    // True when the last tab closes.
    public bool Disconnect(Guid userId, string connectionId)
    {
        lock (gate)
            return people.TryGetValue(userId, out var connections)
                && connections.Remove(connectionId)
                && connections.Count == 0
                && people.Remove(userId);
    }

    // A deactivated account must stop receiving updates at once, not when its pages are closed.
    public void Close(Guid userId)
    {
        List<Action> open;
        lock (gate)
            open = people.TryGetValue(userId, out var connections) ? [.. connections.Values] : [];
        foreach (var close in open) close();
    }
}

// One live connection per open page, for the notifications and the private messages.
[Authorize]
public sealed class NotificationsHub(
    PresenceTracker presence, AppDbContext db, ILogger<NotificationsHub> logger) : Hub
{
    public override async Task OnConnectedAsync()
    {
        if (UserId is { } userId && presence.Connect(userId, Context.ConnectionId, Context.Abort))
            await TellPartnersAsync(userId, online: true);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (UserId is { } userId && presence.Disconnect(userId, Context.ConnectionId))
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

    // Only the people who exchanged messages with this user learn that they are online:
    // opening an empty conversation is not enough.
    private async Task TellPartnersAsync(Guid userId, bool online)
    {
        try
        {
            await SendPresenceAsync(userId, online);
        }
        catch (Exception ex)
        {
            // Presence is a detail: a slow database must not refuse the connection.
            logger.LogWarning(ex, "Could not announce the presence of a user.");
        }
    }

    private async Task SendPresenceAsync(Guid userId, bool online)
    {
        var partners = await db.ConversationMembers
            .Where(m => m.UserId != userId && m.Conversation!.LastMessageAt != null && db.ConversationMembers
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
