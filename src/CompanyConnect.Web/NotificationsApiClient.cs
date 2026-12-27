using System.Net.Http.Json;

namespace CompanyConnect.Web;

public record NotificationDto(Guid Id, string Type, string Message, string? Link, bool IsRead, DateTime CreatedAt);

public class NotificationsApiClient(HttpClient http)
{
    private record ErrorBody(string? Error);

    public async Task<string?> MarkAllReadAsync()
    {
        var response = await http.PostAsync("api/notifications/read-all", null);
        if (response.IsSuccessStatusCode)
            return null;
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
        return body?.Error ?? "Could not mark the notifications as read.";
    }

    public async Task<List<NotificationDto>> GetAsync()
        => await http.GetFromJsonOrDefaultAsync<List<NotificationDto>>("api/notifications") ?? [];

    public async Task<int> GetUnreadCountAsync()
        => await http.GetFromJsonOrDefaultAsync<int>("api/notifications/unread-count");

    public async Task<string?> MarkReadAsync(Guid notificationId)
    {
        var response = await http.PostAsync($"api/notifications/{notificationId}/read", null);
        if (response.IsSuccessStatusCode)
            return null;
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
        return body?.Error ?? "Could not mark the notification as read.";
    }
}
