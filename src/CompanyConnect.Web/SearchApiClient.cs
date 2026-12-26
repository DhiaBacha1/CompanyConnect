namespace CompanyConnect.Web;

public record SearchResultsDto(
    string Query,
    PagedResult<PersonDto> People,
    PagedResult<GroupDto> Groups,
    List<TagCountDto> Tags,
    PagedResult<PostDto> Posts);

public class SearchApiClient(HttpClient http)
{
    public const int MinLength = 2;
    public const int MaxLength = 100;

    public Task<SearchResultsDto?> SearchAsync(string query, int page, int pageSize)
        => http.GetFromJsonOrDefaultAsync<SearchResultsDto>(
            $"api/search?q={Uri.EscapeDataString(query)}&page={page}&pageSize={pageSize}");
}
