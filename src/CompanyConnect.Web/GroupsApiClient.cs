using System.Net.Http.Json;

namespace CompanyConnect.Web;

public record GroupDto(Guid Id, string Name, string Description, bool IsPublic,
    Guid OwnerId, string OwnerName, int MemberCount, bool IsMember, bool IsOwner = false);
public record GroupInvitationDto(Guid Id, Guid GroupId, string GroupName, string InvitedByName, DateTime CreatedAt);
public record GroupMemberDto(Guid UserId, string DisplayName, string Email, DateTime JoinedAt);

public class GroupsApiClient(HttpClient http)
{
    private record ErrorBody(string? Error);

    public async Task<List<GroupInvitationDto>> GetInvitationsAsync()
        => await http.GetFromJsonOrDefaultAsync<List<GroupInvitationDto>>("api/invitations") ?? [];

    public async Task<string?> InviteAsync(Guid groupId, string email)
    {
        var response = await http.PostAsJsonAsync($"api/groups/{groupId}/invitations", new { email });
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.IsSuccessStatusCode) return null;
        var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
        return body?.Error ?? "Could not send the invitation.";
    }

    public async Task<string?> RespondToInvitationAsync(Guid invitationId, bool accept)
    {
        var action = accept ? "accept" : "reject";
        var response = await http.PostAsync($"api/invitations/{invitationId}/{action}", null);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.IsSuccessStatusCode) return null;
        var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
        return body?.Error ?? "Could not respond to the invitation.";
    }

    public async Task<List<GroupMemberDto>> GetMembersAsync(Guid groupId)
        => await http.GetFromJsonOrDefaultAsync<List<GroupMemberDto>>($"api/groups/{groupId}/members") ?? [];

    public async Task<List<GroupDto>> GetGroupsAsync()
        => await http.GetFromJsonOrDefaultAsync<List<GroupDto>>("api/groups") ?? [];

    public async Task<GroupDto> GetGroupAsync(Guid groupId)
        => await http.GetFromJsonOrDefaultAsync<GroupDto>($"api/groups/{groupId}")
            ?? throw new HttpRequestException("The group was not found.");

    public async Task<List<PostDto>> GetGroupPostsAsync(Guid groupId)
        => await http.GetFromJsonOrDefaultAsync<List<PostDto>>($"api/groups/{groupId}/posts") ?? [];

    public async Task<string?> CreateGroupPostAsync(Guid groupId, string content)
    {
        var response = await http.PostAsJsonAsync(
            $"api/groups/{groupId}/posts", new { content });
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
        return body?.Error ?? "Could not publish the group post.";
    }

    public async Task<(GroupDto? Group, string? Error)> CreateGroupAsync(
        string name, string description, bool isPublic)
    {
        var response = await http.PostAsJsonAsync(
            "api/groups", new { name, description, isPublic });
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return (null, "Your session has expired. Please sign in again.");
        if (response.IsSuccessStatusCode)
            return (await response.Content.ReadFromJsonOrDefaultAsync<GroupDto>(), null);

        var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
        return (null, body?.Error ?? "Could not create the group.");
    }

    public async Task<(GroupDto? Group, string? Error)> JoinGroupAsync(Guid groupId)
    {
        var response = await http.PostAsync($"api/groups/{groupId}/join", null);
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return (null, "Your session has expired. Please sign in again.");
        if (response.IsSuccessStatusCode)
            return (await response.Content.ReadFromJsonOrDefaultAsync<GroupDto>(), null);

        var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
        return (null, body?.Error ?? "Could not join the group.");
    }
}
