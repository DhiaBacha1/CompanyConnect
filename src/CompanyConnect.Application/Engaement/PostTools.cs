using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Posts;

namespace CompanyConnect.Application.Engagement;

public record PollOptionDto(Guid Id, string Text, int? Votes);   // Votes is null until the results may be seen

public record PollDto(
    IReadOnlyList<PollOptionDto> Options, int TotalVotes, Guid? MyVote, DateTime ClosesAt, bool IsClosed);

public record NewPoll(IReadOnlyList<string> Options, int Days);

// Polls, bookmarks, announcements and single posts.
public interface IPostToolsService
{
    Task<PostDto> GetPostAsync(Guid postId, CancellationToken ct = default);
    Task<IReadOnlyList<CommentDto>> GetCommentsAsync(IReadOnlyCollection<Guid> postIds, CancellationToken ct = default);

    Task AddPollAsync(Guid postId, NewPoll poll, CancellationToken ct = default);
    Task<PollDto> VoteAsync(Guid postId, Guid optionId, CancellationToken ct = default);

    Task SetSavedAsync(Guid postId, bool saved, CancellationToken ct = default);
    Task<PagedResult<PostDto>> GetSavedAsync(int page, int pageSize, CancellationToken ct = default);

    Task<IReadOnlyList<PostDto>> GetPinnedAsync(CancellationToken ct = default);
    Task SetPinnedAsync(Guid postId, bool pinned, CancellationToken ct = default);   // administrators only
}

public static class PollRules
{
    public const int MinOptions = 2;
    public const int MaxOptions = 6;
    public const int MaxOptionLength = 100;
    public const int DefaultDays = 7;
    public const int MaxDays = 30;

    // Returns null when the post has no poll, or throws ArgumentException.
    public static NewPoll? Parse(IEnumerable<string?>? options, int? days)
    {
        var clean = (options ?? []).Select(o => o?.Trim() ?? "").Where(o => o.Length > 0).ToList();
        if (clean.Count == 0)
            return null;
        if (clean.Count is < MinOptions or > MaxOptions)
            throw new ArgumentException($"A poll needs {MinOptions} to {MaxOptions} options.");
        if (clean.Any(o => o.Length > MaxOptionLength))
            throw new ArgumentException($"A poll option cannot exceed {MaxOptionLength} characters.");
        if (clean.Distinct(StringComparer.OrdinalIgnoreCase).Count() != clean.Count)
            throw new ArgumentException("The poll has the same option twice.");
        var duration = days ?? DefaultDays;
        if (duration is < 1 or > MaxDays)
            throw new ArgumentException($"A poll stays open for 1 to {MaxDays} days.");
        return new NewPoll(clean, duration);
    }
}
