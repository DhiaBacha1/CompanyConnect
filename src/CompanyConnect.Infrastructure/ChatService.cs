using CompanyConnect.Application.Chat;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Media;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

// Every method starts from the conversations of the current user: nobody else, administrators included,
// can read a conversation through the API.
public sealed class ChatService(
    AppDbContext db,
    ICurrentUser currentUser,
    IChatPublisher publisher,
    IPresence presence,
    TimeProvider clock,
    IPhotoStore photos) : IChatService
{
    private const int MaxConversations = 100;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // =====================================================================
    //  Conversations
    // =====================================================================

    public async Task<IReadOnlyList<ConversationDto>> GetConversationsAsync(CancellationToken ct = default)
        => await LoadAsync(MyConversations()
            .Where(c => c.LastMessageAt != null)   // an opened window without a message is not listed
            .OrderByDescending(c => c.LastMessageAt)
            .Take(MaxConversations), ct);

    public async Task<ConversationDto> GetConversationAsync(Guid conversationId, CancellationToken ct = default)
        => (await LoadAsync(MyConversations().Where(c => c.Id == conversationId), ct)).FirstOrDefault()
            ?? throw ConversationNotFound();

    // Finds the conversation with this person, or starts it.
    public async Task<ConversationDto> OpenAsync(Guid otherUserId, CancellationToken ct = default)
    {
        var me = currentUser.UserId;
        if (otherUserId == me)
            throw new ArgumentException("Choose somebody else to talk to.");

        var key = Conversation.KeyFor(me, otherUserId);
        var id = await FindAsync(key, ct);
        if (id is null)
        {
            if (!await db.DomainUsers.AnyAsync(u => u.Id == otherUserId, ct))
                throw new KeyNotFoundException("This person was not found.");
            if (await IsDeactivatedAsync(otherUserId, ct))
                throw new ArgumentException("This account is no longer active.");

            var conversation = new Conversation { DirectKey = key, CreatedAt = Now };
            db.Conversations.Add(conversation);
            db.ConversationMembers.AddRange(
                new ConversationMember { ConversationId = conversation.Id, UserId = me },
                new ConversationMember { ConversationId = conversation.Id, UserId = otherUserId });
            try
            {
                await db.SaveChangesAsync(ct);
                id = conversation.Id;
            }
            catch (DbUpdateException)
            {
                // Both people opened it at the same time: use the one that was saved.
                db.ChangeTracker.Clear();
                id = await FindAsync(key, ct);
                if (id is null) throw;
            }
        }
        return await GetConversationAsync(id.Value, ct);
    }

    public Task<int> CountUnreadAsync(CancellationToken ct = default)
    {
        var me = currentUser.UserId;
        return db.ConversationMembers
            .Where(m => m.UserId == me)
            .CountAsync(m => db.ChatMessages.Any(x => x.ConversationId == m.ConversationId
                && x.SenderId != me && x.DeletedAt == null
                && (m.LastReadAt == null || x.SentAt > m.LastReadAt)), ct);
    }

    // =====================================================================
    //  Messages
    // =====================================================================

    public async Task<ChatPageDto> GetMessagesAsync(
        Guid conversationId, Guid? before, int take, CancellationToken ct = default)
    {
        await EnsureMemberAsync(conversationId, ct);
        take = Math.Clamp(take, 1, 100);

        var query = db.ChatMessages.Where(m => m.ConversationId == conversationId);
        if (before is not null)
        {
            var limit = await query.Where(m => m.Id == before).Select(m => (DateTime?)m.SentAt).FirstOrDefaultAsync(ct)
                ?? throw MessageNotFound();
            query = query.Where(m => m.SentAt < limit);
        }

        var ids = await query.OrderByDescending(m => m.SentAt).Take(take + 1).Select(m => m.Id).ToListAsync(ct);
        var messages = await LoadMessagesAsync(ids.Take(take).ToList(), ct);
        return new ChatPageDto(messages, ids.Count > take);
    }

    public async Task<ChatMessageDto> SendAsync(
        Guid conversationId, string? text, UploadedImage? image, CancellationToken ct = default)
    {
        var clean = text?.Trim() ?? "";
        if (clean.Length == 0 && image is null)
            throw new ArgumentException("Write a message first.");
        if (clean.Length > ChatRules.MaxTextLength)
            throw new ArgumentException($"A message cannot exceed {ChatRules.MaxTextLength} characters.");
        var imageType = image is null ? null : CheckImage(image);

        var members = await GetMembersAsync(conversationId, ct);
        var me = currentUser.UserId;
        foreach (var other in members.Where(id => id != me))
            if (await IsDeactivatedAsync(other, ct))
                throw new ArgumentException("This account is no longer active, so it cannot receive messages.");

        var message = new ChatMessage { ConversationId = conversationId, SenderId = me, Text = clean, SentAt = Now };
        db.ChatMessages.Add(message);
        if (image is not null)
        {
            var stored = await photos.SaveAsync(image.Data, imageType!, ct);
            db.ChatImages.Add(new ChatImage
            {
                MessageId = message.Id, ContentType = imageType!, Data = stored.Data, BlobName = stored.BlobName
            });
        }
        var conversation = await db.Conversations.FirstAsync(c => c.Id == conversationId, ct);
        conversation.LastMessageAt = message.SentAt;
        // Answering means having read what came before.
        var mine = await db.ConversationMembers.FirstAsync(m => m.ConversationId == conversationId && m.UserId == me, ct);
        mine.LastReadAt = message.SentAt;
        await db.SaveChangesAsync(ct);

        return await PublishAsync(message.Id, members, isNew: true, ct);
    }

    // Erases the text, the photo and the reactions for both people. A mention that something was unsent remains.
    public async Task UnsendAsync(Guid messageId, CancellationToken ct = default)
    {
        var (message, members) = await FindMessageAsync(messageId, ct);
        if (message.SenderId != currentUser.UserId)
            throw new UnauthorizedAccessException("You can only unsend your own messages.");
        if (message.DeletedAt is not null)
            return;

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            await db.ChatImages.Where(i => i.MessageId == messageId).ExecuteDeleteAsync(ct);
            await db.ChatReactions.Where(r => r.MessageId == messageId).ExecuteDeleteAsync(ct);
            message.Text = "";
            message.DeletedAt = Now;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        await PublishAsync(messageId, members, isNew: false, ct);
    }

    public async Task ReactAsync(Guid messageId, string? emoji, CancellationToken ct = default)
    {
        if (emoji is not null && !ChatRules.Emojis.Contains(emoji))
            throw new ArgumentException("This reaction is not available.");
        var (message, members) = await FindMessageAsync(messageId, ct);
        if (message.DeletedAt is not null)
            throw new ArgumentException("This message was unsent.");

        var me = currentUser.UserId;
        var existing = await db.ChatReactions.FirstOrDefaultAsync(r => r.MessageId == messageId && r.UserId == me, ct);
        if (emoji is null)
        {
            if (existing is null) return;
            db.ChatReactions.Remove(existing);
        }
        else if (existing is null)
        {
            db.ChatReactions.Add(new ChatReaction { MessageId = messageId, UserId = me, Emoji = emoji });
        }
        else
        {
            existing.Emoji = emoji;
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new ArgumentException("Your reaction was already being saved. Please try again.");
        }
        await PublishAsync(messageId, members, isNew: false, ct);
    }

    // upTo: the last message on the reader's screen. One that has just arrived stays unread.
    public async Task MarkReadAsync(Guid conversationId, Guid upTo, CancellationToken ct = default)
    {
        var members = await GetMembersAsync(conversationId, ct);
        var me = currentUser.UserId;
        var latest = await db.ChatMessages.Where(m => m.ConversationId == conversationId && m.Id == upTo)
            .Select(m => (DateTime?)m.SentAt).FirstOrDefaultAsync(ct) ?? throw MessageNotFound();

        var updated = await db.ConversationMembers
            .Where(m => m.ConversationId == conversationId && m.UserId == me
                && (m.LastReadAt == null || m.LastReadAt < latest))
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.LastReadAt, (DateTime?)latest), ct);
        if (updated > 0)
            await publisher.ReadAsync(members, conversationId, me, latest, ct);
    }

    public async Task<PostImageFile> GetImageAsync(Guid messageId, CancellationToken ct = default)
    {
        var (message, _) = await FindMessageAsync(messageId, ct);
        var image = await db.ChatImages.AsNoTracking().FirstOrDefaultAsync(i => i.MessageId == messageId, ct)
            ?? throw MessageNotFound();
        var data = await photos.LoadAsync(image.Data, image.BlobName, ct) ?? throw MessageNotFound();
        return new PostImageFile(data, image.ContentType, message.SentAt);
    }

    // =====================================================================
    //  Helpers
    // =====================================================================

    private IQueryable<Conversation> MyConversations()
    {
        var me = currentUser.UserId;
        return db.Conversations.AsNoTracking()
            .Where(c => db.ConversationMembers.Any(m => m.ConversationId == c.Id && m.UserId == me));
    }

    private async Task<List<ConversationDto>> LoadAsync(IQueryable<Conversation> conversations, CancellationToken ct)
    {
        var me = currentUser.UserId;
        var now = clock.GetUtcNow();
        var rows = await conversations.Select(c => new
        {
            c.Id,
            Mine = db.ConversationMembers.Where(m => m.ConversationId == c.Id && m.UserId == me)
                .Select(m => m.LastReadAt).FirstOrDefault(),
            Other = db.ConversationMembers.Where(m => m.ConversationId == c.Id && m.UserId != me)
                .Select(m => new { m.UserId, m.User!.DisplayName, m.LastReadAt }).FirstOrDefault(),
            LastMessageId = db.ChatMessages.Where(m => m.ConversationId == c.Id)
                .OrderByDescending(m => m.SentAt).Select(m => (Guid?)m.Id).FirstOrDefault()
        }).ToListAsync(ct);
        rows = rows.Where(r => r.Other is not null).ToList();

        var ids = rows.Select(r => r.Id).ToList();
        var unread = await db.ChatMessages
            .Where(m => ids.Contains(m.ConversationId) && m.SenderId != me && m.DeletedAt == null)
            .Join(db.ConversationMembers.Where(x => x.UserId == me), m => m.ConversationId, x => x.ConversationId,
                (m, x) => new { m.ConversationId, m.SentAt, x.LastReadAt })
            .Where(x => x.LastReadAt == null || x.SentAt > x.LastReadAt)
            .GroupBy(x => x.ConversationId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var last = (await LoadMessagesAsync(rows.Where(r => r.LastMessageId != null)
            .Select(r => r.LastMessageId!.Value).ToList(), ct)).ToDictionary(m => m.ConversationId);
        var others = rows.Select(r => r.Other!.UserId).ToList();
        var deactivated = (await db.Users
                .Where(u => others.Contains(u.Id) && u.LockoutEnabled && u.LockoutEnd > now)
                .Select(u => u.Id).ToListAsync(ct))
            .ToHashSet();

        return rows.Select(r => new ConversationDto(
            r.Id,
            r.Other!.UserId,
            r.Other.DisplayName,
            r.LastMessageId is not null && presence.IsOnline(r.Other.UserId),
            !deactivated.Contains(r.Other.UserId),
            r.Other.LastReadAt,
            unread.GetValueOrDefault(r.Id),
            last.GetValueOrDefault(r.Id))).ToList();
    }

    // Oldest first.
    private async Task<List<ChatMessageDto>> LoadMessagesAsync(List<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0)
            return [];
        var messages = await db.ChatMessages.AsNoTracking()
            .Where(m => ids.Contains(m.Id))
            .OrderBy(m => m.SentAt)
            .Select(m => new
            {
                m.Id, m.ConversationId, m.SenderId, m.Sender!.DisplayName, m.Text, m.SentAt, m.DeletedAt,
                HasImage = db.ChatImages.Any(i => i.MessageId == m.Id)
            })
            .ToListAsync(ct);
        var reactions = (await db.ChatReactions.AsNoTracking()
                .Where(r => ids.Contains(r.MessageId))
                .Select(r => new { r.MessageId, r.UserId, r.Emoji })
                .ToListAsync(ct))
            .ToLookup(r => r.MessageId, r => new ChatReactionDto(r.UserId, r.Emoji));

        return messages.Select(m => new ChatMessageDto(
            m.Id, m.ConversationId, m.SenderId, m.DisplayName, m.Text, m.SentAt,
            m.DeletedAt is not null, m.HasImage, reactions[m.Id].ToList())).ToList();
    }

    private async Task<ChatMessageDto> PublishAsync(Guid messageId, List<Guid> members, bool isNew, CancellationToken ct)
    {
        var dto = (await LoadMessagesAsync([messageId], ct)).Single();
        await publisher.MessageAsync(members, dto, isNew, ct);
        return dto;
    }

    private async Task<List<Guid>> GetMembersAsync(Guid conversationId, CancellationToken ct)
    {
        var members = await db.ConversationMembers
            .Where(m => m.ConversationId == conversationId).Select(m => m.UserId).ToListAsync(ct);
        return members.Contains(currentUser.UserId) ? members : throw ConversationNotFound();
    }

    private Task EnsureMemberAsync(Guid conversationId, CancellationToken ct) => GetMembersAsync(conversationId, ct);

    // Somebody else's message is "not found", exactly like one that does not exist.
    private async Task<(ChatMessage Message, List<Guid> Members)> FindMessageAsync(Guid messageId, CancellationToken ct)
    {
        var message = await db.ChatMessages.FirstOrDefaultAsync(m => m.Id == messageId, ct) ?? throw MessageNotFound();
        var members = await db.ConversationMembers
            .Where(m => m.ConversationId == message.ConversationId).Select(m => m.UserId).ToListAsync(ct);
        return members.Contains(currentUser.UserId) ? (message, members) : throw MessageNotFound();
    }

    private Task<Guid?> FindAsync(string key, CancellationToken ct)
        => db.Conversations.Where(c => c.DirectKey == key).Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);

    private Task<bool> IsDeactivatedAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return db.Users.AnyAsync(u => u.Id == userId && u.LockoutEnabled && u.LockoutEnd > now, ct);
    }

    private static string CheckImage(UploadedImage image)
    {
        if (image.Data.Length > PostExtrasService.MaxImageBytes)
            throw new ArgumentException("The photo is larger than 5 MB.");
        return PostExtrasService.DetectImageType(image.Data)
            ?? throw new ArgumentException("This file is not a supported image (JPEG, PNG, WebP or GIF).");
    }

    private static KeyNotFoundException ConversationNotFound() => new("Conversation not found.");
    private static KeyNotFoundException MessageNotFound() => new("Message not found.");
}
