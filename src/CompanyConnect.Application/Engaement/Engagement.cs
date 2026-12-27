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
    bool Saved = false);

// The token opens this photo for a few hours (see MediaLinks).
public record PostImageLink(Guid Id, string Token);

public record UploadedImage(byte[] Data, string FileName);

public record PostImageFile(byte[] Data, string ContentType, DateTime CreatedAt);

public interface IPostExtrasService
{
    Task<IReadOnlyList<PostExtrasDto>> GetExtrasAsync(IReadOnlyCollection<Guid> postIds, CancellationToken ct = default);
    Task<ReactionResultDto> SetReactionAsync(Guid postId, string type, CancellationToken ct = default);
    void ValidateImages(IReadOnlyList<UploadedImage> images);
    Task AddImagesAsync(Guid postId, IReadOnlyList<UploadedImage> images, CancellationToken ct = default);
    Task<PostImageFile?> GetImageAsync(Guid imageId, CancellationToken ct = default);
}