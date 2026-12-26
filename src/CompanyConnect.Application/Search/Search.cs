using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Community;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Groups;
using CompanyConnect.Application.Posts;

namespace CompanyConnect.Application.Search;

// People, groups and hashtags: the best matches. Posts: one page, most recent first.
public record SearchResultsDto(
    string Query,
    PagedResult<PersonDto> People,
    PagedResult<GroupDto> Groups,
    IReadOnlyList<TagCountDto> Tags,
    PagedResult<PostDto> Posts);

public interface ISearchService
{
    Task<SearchResultsDto> SearchAsync(string? query, int page, int pageSize, CancellationToken ct = default);
}

// What the user typed, cleaned up.
public sealed record SearchQuery(string Text, string Name, IReadOnlyList<string> Words)
{
    public const int MinLength = 2;
    public const int MaxLength = 100;
    private const int MaxWords = 6;

    public static SearchQuery Parse(string? input)
    {
        var words = (input ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var text = string.Join(' ', words);
        // "@Ann" and "#budget" also find the person and the hashtag without their symbol.
        var name = text.TrimStart('@', '#');
        if (name.Length < MinLength)
            throw new ArgumentException($"Type at least {MinLength} characters.");
        if (text.Length > MaxLength)
            throw new ArgumentException($"A search cannot exceed {MaxLength} characters.");

        return new SearchQuery(
            text, name, words.Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxWords).ToList());
    }
}
