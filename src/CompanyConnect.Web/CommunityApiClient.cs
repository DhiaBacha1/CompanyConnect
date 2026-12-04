using System.Net;

namespace CompanyConnect.Web;

public record PersonDto(Guid Id, string DisplayName, string Email, string Department, string JobTitle);

public record PendingInvitationDto(Guid Id, Guid UserId, string DisplayName, string Email, DateTime CreatedAt);

public class CommunityApiClient(HttpClient http)
{
    public Task<PagedResult<PersonDto>?> SearchPeopleAsync(
        string? search, int page, int pageSize, CancellationToken cancellationToken = default)
        => http.GetFromJsonOrDefaultAsync<PagedResult<PersonDto>>(
            $"api/people?search={Uri.EscapeDataString(search ?? "")}&page={page}&pageSize={pageSize}",
            cancellationToken);

    public async Task<List<PendingInvitationDto>> GetPendingInvitationsAsync(
        Guid groupId, CancellationToken cancellationToken = default)
        => await http.GetFromJsonOrDefaultAsync<List<PendingInvitationDto>>(
            $"api/groups/{groupId}/invitations", cancellationToken) ?? [];

    // The methods below return null on success, or an error message.

    public async Task<string?> CancelInvitationAsync(Guid groupId, Guid invitationId)
    {
        var response = await http.DeleteAsync($"api/groups/{groupId}/invitations/{invitationId}");
        return await ReadErrorAsync(response, "Could not cancel the invitation.");
    }

    public async Task<string?> RemoveMemberAsync(Guid groupId, Guid userId)
    {
        var response = await http.DeleteAsync($"api/groups/{groupId}/members/{userId}");
        return await ReadErrorAsync(response, "Could not remove this member.");
    }

    public async Task<string?> LeaveGroupAsync(Guid groupId)
    {
        var response = await http.PostAsync($"api/groups/{groupId}/leave", null);
        return await ReadErrorAsync(response, "Could not leave the group.");
    }
    public async Task<(GroupDto? Group, string? Error)> UpdateGroupAsync(
    Guid groupId, string name, string description, bool isPublic)
    {
        var response = await http.PutAsJsonAsync($"api/groups/{groupId}", new { name, description, isPublic });
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return (null, "Your session has expired. Please sign in again.");
        if (response.IsSuccessStatusCode)
            return (await response.Content.ReadFromJsonOrDefaultAsync<GroupDto>(), null);

        var body = await response.Content.ReadFromJsonOrDefaultAsync<PostsApiClient.ErrorBody>();
        return (null, body?.Error ?? "Could not update the group.");
    }

    public async Task<string?> DeleteGroupAsync(Guid groupId)
    {
        var response = await http.DeleteAsync($"api/groups/{groupId}");
        return await ReadErrorAsync(response, "Could not delete the group.");
    }

    public async Task<string?> TransferOwnershipAsync(Guid groupId, Guid newOwnerId)
    {
        var response = await http.PostAsync($"api/groups/{groupId}/members/{newOwnerId}/make-owner", null);
        return await ReadErrorAsync(response, "Could not transfer the ownership.");
    }
    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response, string fallback)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonOrDefaultAsync<PostsApiClient.ErrorBody>();
        return body?.Error ?? fallback;
    }
}