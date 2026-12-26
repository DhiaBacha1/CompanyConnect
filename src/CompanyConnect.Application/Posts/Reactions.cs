using CompanyConnect.Domain.Entities;
using CompanyConnect.Application.Notifications;

namespace CompanyConnect.Application.Posts;

public record ToggleReactionCommand(Guid PostId, string Type = "Like");
public record ReactionSummaryDto(Guid PostId, string Type, int Count, bool CurrentUserReacted);

public interface IReactionRepository
{
    Task<ReactionSummaryDto> ToggleAsync(Guid postId, Guid userId, string type, CancellationToken ct = default);
    Task<Guid?> GetPostAuthorIdAsync(Guid postId, CancellationToken ct = default);
    Task<Guid?> GetPostGroupIdAsync(Guid postId, CancellationToken ct = default);
}

public class ToggleReactionHandler(
    IReactionRepository reactions,
    ICurrentUser currentUser,
    INotificationService notifications)
{
    public const string LikeType = "Like";

    public async Task<ReactionSummaryDto> HandleAsync(
        ToggleReactionCommand cmd, CancellationToken ct = default)
    {
        if (cmd.PostId == Guid.Empty)
            throw new ArgumentException("Post ID is required.");
        if (!string.Equals(cmd.Type, LikeType, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Unsupported reaction type.");

        var result = await reactions.ToggleAsync(cmd.PostId, currentUser.UserId, LikeType, ct);
        var postAuthorId = await reactions.GetPostAuthorIdAsync(cmd.PostId, ct);
        if (result.CurrentUserReacted && postAuthorId is not null && postAuthorId != currentUser.UserId)
        {
            await notifications.NotifyAsync(
                postAuthorId.Value,
                NotificationType.Reaction,
                $"{currentUser.DisplayName} liked your post.",
                PostLinks.For(cmd.PostId, await reactions.GetPostGroupIdAsync(cmd.PostId, ct)),
                ct);
        }

        return result;
    }
}
