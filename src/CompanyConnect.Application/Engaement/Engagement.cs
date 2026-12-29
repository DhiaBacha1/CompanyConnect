using CompanyConnect.Application.Media;
namespace CompanyConnect.Application.Engagement;

public static class ReactionTypes
{
    public static readonly string[] All = ["Like", "Love", "Celebrate", "Insightful", "Funny"];

    // Returns the canonical name ("love" -> "Love"), or null when the type is unknown.
    public static string? Normalize(string? type)
        => All.FirstOrDefault(t => string.Equals(t, type?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string Emoji(string type) => type switch
    {
        "Love" => "❤️",
        "Celebrate" => "👏",
        "Insightful" => "💡",
        "Funny" => "😂",
        _ => "👍"
    };
}

public record ReactionCountDto(string Type, int Count);

public record ReactionResultDto(Guid PostId, IReadOnlyList<ReactionCountDto> Reactions, string? MyReaction);

// Everything a post card needs besides the post itself.
public record PostExtrasDto(
    Guid PostId,
    IReadOnlyList<ReactionCountDto> Reactions,
    string? MyReaction,
    IReadOnlyList<PostImageLink> Images,
    IReadOnlyList<MentionDto>? Mentions = null,
    IReadOnlyList<CommentMentionDto>? CommentMentions = null,
    PollDto? Poll = null,
    bool Saved = false,
    IReadOnlyList<PostDocumentDto>? Documents = null);

// The token opens this photo for a few hours (see MediaLinks).
public record PostImageLink(Guid Id, string Token);

public record UploadedImage(byte[] Data, string FileName);

public record PostImageFile(byte[] Data, string ContentType, DateTime CreatedAt);

public interface IPostExtrasService
{
    Task<IReadOnlyList<PostExtrasDto>> GetExtrasAsync(IReadOnlyCollection<Guid> postIds, CancellationToken ct = default);
    Task<ReactionResultDto> SetReactionAsync(Guid postId, string type, CancellationToken ct = default);
    // In two steps, so that a bad file or a storage failure never leaves a post without its files.
    Task<PostMedia> StoreAsync(IReadOnlyList<UploadedImage> images, IReadOnlyList<UploadedDocument> documents, CancellationToken ct = default);
    Task AttachAsync(Guid postId, PostMedia media, CancellationToken ct = default);
    Task<PostImageFile?> GetImageAsync(Guid imageId, CancellationToken ct = default);
    Task<string> GetDocumentTokenAsync(Guid documentId, CancellationToken ct = default);
    Task<PostDocumentFile?> GetDocumentAsync(Guid documentId, CancellationToken ct = default);
}