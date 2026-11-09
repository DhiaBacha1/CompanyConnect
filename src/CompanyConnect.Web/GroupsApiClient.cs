using System.Net.Http.Json;

namespace CompanyConnect.Web;

public record GroupDto(Guid Id, string Name, string Description, bool IsPublic,
    Guid OwnerId, string OwnerName, int MemberCount, bool IsMember);

public class GroupsApiClient(HttpClient http)
{
    private record ErrorBody(string? Error);

    public async Task<List<GroupDto>> GetGroupsAsync()
        => await http.GetFromJsonAsync<List<GroupDto>>("api/groups") ?? [];

    public async Task<GroupDto> GetGroupAsync(Guid groupId)
        => await http.GetFromJsonAsync<GroupDto>($"api/groups/{groupId}")
            ?? throw new HttpRequestException("The group was not found.");

    public async Task<List<PostDto>> GetGroupPostsAsync(Guid groupId)
        => await http.GetFromJsonAsync<List<PostDto>>($"api/groups/{groupId}/posts") ?? [];

    public async Task<string?> CreateGroupPostAsync(Guid groupId, string content)
    {
        var response = await http.PostAsJsonAsync(
            $"api/groups/{groupId}/posts", new { content });
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonAsync<ErrorBody>();
        return body?.Error ?? "Could not publish the group post.";
    }

    public async Task<(GroupDto? Group, string? Error)> CreateGroupAsync(
        string name, string description, bool isPublic)
    {
        var response = await http.PostAsJsonAsync(
            "api/groups", new { name, description, isPublic });
        if (response.IsSuccessStatusCode)
            return (await response.Content.ReadFromJsonAsync<GroupDto>(), null);

        var body = await response.Content.ReadFromJsonAsync<ErrorBody>();
        return (null, body?.Error ?? "Could not create the group.");
    }

    public async Task<(GroupDto? Group, string? Error)> JoinGroupAsync(Guid groupId)
    {
        var response = await http.PostAsync($"api/groups/{groupId}/join", null);
        if (response.IsSuccessStatusCode)
            return (await response.Content.ReadFromJsonAsync<GroupDto>(), null);

        var body = await response.Content.ReadFromJsonAsync<ErrorBody>();
        return (null, body?.Error ?? "Could not join the group.");
    }
}
