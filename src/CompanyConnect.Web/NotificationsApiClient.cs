using System.Net.Http.Json;
using Microsoft.AspNetCore.SignalR.Client;

namespace CompanyConnect.Web;

public record NotificationDto(Guid Id, string Type, string Message, string? Link, bool IsRead, DateTime CreatedAt);

public class NotificationsApiClient(HttpClient http, AuthTokenStore tokenStore, IConfiguration configuration) : IAsyncDisposable
{
    private record ErrorBody(string? Error);
    private readonly HubConnection connection = new HubConnectionBuilder()
        .WithUrl(new Uri(new Uri(configuration["ApiBaseUrl"]!), "hubs/notifications"), options =>
        {
            options.AccessTokenProvider = () => Task.FromResult(tokenStore.Token);
        })
        .WithAutomaticReconnect()
        .Build();

    public event Action<NotificationDto>? NotificationReceived;
    public event Action? UnreadCountChanged;
    public async Task<string?> MarkAllReadAsync()
    {
        var response = await http.PostAsync("api/notifications/read-all", null);
        if (response.IsSuccessStatusCode)
        {
            UnreadCountChanged?.Invoke();
            return null;
        }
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
        {
            UnreadCountChanged?.Invoke();
            return null;
        }
        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        var body = await response.Content.ReadFromJsonOrDefaultAsync<ErrorBody>();
        return body?.Error ?? "Could not mark the notification as read.";
    }

    public async Task StartAsync()
    {
        connection.On<NotificationDto>("NotificationReceived",
            notification =>
            {
                NotificationReceived?.Invoke(notification);
                UnreadCountChanged?.Invoke();
            });
        if (connection.State == HubConnectionState.Disconnected && tokenStore.IsAuthenticated)
            await connection.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await connection.DisposeAsync();
    }
}
