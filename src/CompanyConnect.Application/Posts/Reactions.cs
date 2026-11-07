using CompanyConnect.Domain.Entities;

namespace CompanyConnect.Application.Posts;

public record ToggleReactionCommand(Guid PostId, string Type = "Like");
public record ReactionSummaryDto(Guid PostId, string Type, int Count, bool CurrentUserReacted);

public interface IReactionRepository
{
    Task<ReactionSummaryDto> ToggleAsync(Guid postId, Guid userId, string type, CancellationToken ct = default);
}

public class ToggleReactionHandler(IReactionRepository reactions, ICurrentUser currentUser)
{
    public const string LikeType = "Like";

    public Task<ReactionSummaryDto> HandleAsync(ToggleReactionCommand cmd, CancellationToken ct = default)
    {
        if (cmd.PostId == Guid.Empty)
            throw new ArgumentException("Post ID is required.");
        if (!string.Equals(cmd.Type, LikeType, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Unsupported reaction type.");

        return reactions.ToggleAsync(cmd.PostId, currentUser.UserId, LikeType, ct);
    }
}
