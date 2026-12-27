using CompanyConnect.Application.Engagement;

namespace CompanyConnect.Application.Chat;

public record ConversationDto(
    Guid Id,
    Guid OtherId,
    string OtherName,
    bool OtherOnline,              // only once somebody has written
    bool CanReply,                 // false when the other account was deactivated
    DateTime? OtherReadAt,
    int Unread,
    ChatMessageDto? LastMessage);

public record ChatReactionDto(Guid UserId, string Emoji);

public record ChatMessageDto(
    Guid Id,
    Guid ConversationId,
    Guid SenderId,
    string SenderName,
    string Text,
    DateTime SentAt,
    bool IsDeleted,
    bool HasImage,
    IReadOnlyList<ChatReactionDto> Reactions);

public record ChatPageDto(IReadOnlyList<ChatMessageDto> Messages, bool HasMore);   // oldest first

public interface IChatService
{
    Task<IReadOnlyList<ConversationDto>> GetConversationsAsync(CancellationToken ct = default);
    Task<ConversationDto> GetConversationAsync(Guid conversationId, CancellationToken ct = default);
    Task<ConversationDto> OpenAsync(Guid otherUserId, CancellationToken ct = default);
    Task<int> CountUnreadAsync(CancellationToken ct = default);   // conversations, not messages

    Task<ChatPageDto> GetMessagesAsync(Guid conversationId, Guid? before, int take, CancellationToken ct = default);
    Task<ChatMessageDto> SendAsync(Guid conversationId, string? text, UploadedImage? image, CancellationToken ct = default);
    Task UnsendAsync(Guid messageId, CancellationToken ct = default);
    Task ReactAsync(Guid messageId, string? emoji, CancellationToken ct = default);   // null removes the reaction
    Task MarkReadAsync(Guid conversationId, Guid upTo, CancellationToken ct = default);
    Task<PostImageFile> GetImageAsync(Guid messageId, CancellationToken ct = default);
}

// Live updates for the browsers of the given people.
public interface IChatPublisher
{
    // The same event announces a new message and a change (reaction, unsend).
    Task MessageAsync(IEnumerable<Guid> userIds, ChatMessageDto message, bool isNew, CancellationToken ct = default);
    Task ReadAsync(IEnumerable<Guid> userIds, Guid conversationId, Guid readerId, DateTime readAt, CancellationToken ct = default);
}

public interface IPresence
{
    bool IsOnline(Guid userId);
}

// The pages a person has open right now.
public interface ILiveSessions
{
    void Close(Guid userId);
}

public static class ChatRules
{
    public const int MaxTextLength = 2000;
    public static readonly string[] Emojis = ["👍", "❤️", "😂", "😮", "😢", "🎉"];
}
