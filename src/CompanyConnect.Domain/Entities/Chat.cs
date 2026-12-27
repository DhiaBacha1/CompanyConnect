namespace CompanyConnect.Domain.Entities;

// A private conversation. Two people today; the members have their own table so that groups can come later.
public class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string DirectKey { get; set; } = "";     // both user ids in order: one conversation per pair
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastMessageAt { get; set; }    // null until somebody writes

    public static string KeyFor(Guid a, Guid b)
        => a.CompareTo(b) < 0 ? $"{a:N}:{b:N}" : $"{b:N}:{a:N}";
}

public class ConversationMember
{
    public Guid ConversationId { get; set; }
    public Conversation? Conversation { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public DateTime? LastReadAt { get; set; }       // the date of the last message they saw
}

public class ChatMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConversationId { get; set; }
    public Conversation? Conversation { get; set; }
    public Guid SenderId { get; set; }
    public User? Sender { get; set; }
    public string Text { get; set; } = "";
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
    public DateTime? DeletedAt { get; set; }        // unsent: the text and the photo are erased
}

// Apart from the message, so that the bytes are never loaded with the text.
public class ChatImage
{
    public Guid MessageId { get; set; }
    public ChatMessage? Message { get; set; }
    public string ContentType { get; set; } = "";
    public byte[] Data { get; set; } = [];
    public string? BlobName { get; set; }   // set when the photo is in Azure Blob Storage: Data is then empty
}

public class ChatReaction
{
    public Guid MessageId { get; set; }
    public ChatMessage? Message { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public string Emoji { get; set; } = "";
}
