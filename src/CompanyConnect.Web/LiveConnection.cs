using Microsoft.AspNetCore.SignalR.Client;

namespace CompanyConnect.Web;

// The single live connection of a browser tab, shared by every component of the page.
public sealed class LiveConnection : IAsyncDisposable
{
    private readonly AuthTokenStore auth;
    private readonly HubConnection connection;
    private readonly CancellationTokenSource closing = new();
    private bool started;
    private Guid? owner;   // the person this connection was opened for

    public event Action<NotificationDto>? NotificationReceived;
    public event Action<ChatMessageDto, bool>? MessageChanged;      // bool: a new message, not an update
    public event Action<Guid, Guid, DateTime>? MessagesRead;         // conversation, reader, up to
    public event Action<Guid, Guid>? Typing;                         // conversation, person
    public event Action<Guid, bool>? PresenceChanged;                // person, online
    public event Action? Reconnected;                                // something may have been missed

    public LiveConnection(
        AuthTokenStore auth, IConfiguration configuration, CircuitServicesAccessor accessor, IServiceProvider services)
    {
        this.auth = auth;
        connection = new HubConnectionBuilder()
            .WithUrl(new Uri(new Uri(configuration["ApiBaseUrl"]!), "hubs/notifications"),
                options => options.AccessTokenProvider = () => Task.FromResult(auth.Token))
            .WithAutomaticReconnect(new KeepTrying())
            .Build();

        // These handlers run outside Blazor: give them the services of this tab,
        // so that the API calls they trigger carry the user's token.
        void Raise(Action action)
        {
            if (auth.UserId != owner) return;   // signed out, or somebody else: not their messages
            accessor.Services = services;
            action();
        }

        connection.On<NotificationDto>("NotificationReceived", n => Raise(() => NotificationReceived?.Invoke(n)));
        connection.On<ChatMessageDto, bool>("ChatMessage", (m, isNew) => Raise(() => MessageChanged?.Invoke(m, isNew)));
        connection.On<Guid, Guid, DateTime>("ChatRead", (c, u, at) => Raise(() => MessagesRead?.Invoke(c, u, at)));
        connection.On<Guid, Guid>("ChatTyping", (c, u) => Raise(() => Typing?.Invoke(c, u)));
        connection.On<Guid, bool>("PresenceChanged", (u, online) => Raise(() => PresenceChanged?.Invoke(u, online)));
        // The server ended the connection: try again, unless the page is closing.
        connection.Closed += async _ =>
        {
            started = false;
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), closing.Token);
                await StartAsync();
                if (IsConnected) Raise(() => Reconnected?.Invoke());
            }
            catch (OperationCanceledException)
            {
                // closing
            }
        };
        connection.Reconnected += _ =>
        {
            Raise(() => Reconnected?.Invoke());
            return Task.CompletedTask;
        };
    }

    // Live updates are a bonus: when they fail, the pages still work, and we try again later.
    public async Task StartAsync()
    {
        if (started || !auth.IsAuthenticated) return;
        started = true;
        owner = auth.UserId;
        while (!closing.IsCancellationRequested)
        {
            try
            {
                await connection.StartAsync(closing.Token);
                return;
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(15), closing.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    public bool IsConnected => connection.State == HubConnectionState.Connected;

    public async Task SendTypingAsync(Guid conversationId)
    {
        if (connection.State != HubConnectionState.Connected) return;
        try
        {
            await connection.SendAsync("Typing", conversationId);
        }
        catch (Exception)
        {
            // not worth an error message
        }
    }

    public async ValueTask DisposeAsync()
    {
        await closing.CancelAsync();
        await connection.DisposeAsync();
    }

    private sealed class KeepTrying : IRetryPolicy
    {
        public TimeSpan? NextRetryDelay(RetryContext context) => context.PreviousRetryCount switch
        {
            0 => TimeSpan.Zero,
            < 3 => TimeSpan.FromSeconds(3),
            < 10 => TimeSpan.FromSeconds(10),
            _ => TimeSpan.FromSeconds(30)
        };
    }
}

// The numbers on the badges, always up to date.
public sealed class UnreadCounters
{
    private readonly NotificationsApiClient notifications;
    private readonly ChatApiClient chat;

    public int Notifications { get; private set; }
    public int Conversations { get; private set; }
    public event Action? Changed;

    public UnreadCounters(
        LiveConnection live, AuthTokenStore auth, NotificationsApiClient notifications, ChatApiClient chat)
    {
        this.notifications = notifications;
        this.chat = chat;
        live.NotificationReceived += notification => _ = RefreshNotificationsAsync();
        live.MessageChanged += (message, isNew) => _ = RefreshConversationsAsync();
        live.MessagesRead += (conversation, reader, at) =>
        {
            if (reader == auth.UserId) _ = RefreshConversationsAsync();
        };
        live.Reconnected += () => _ = RefreshAsync();
    }

    public Task RefreshAsync() => Task.WhenAll(RefreshNotificationsAsync(), RefreshConversationsAsync());

    public async Task RefreshNotificationsAsync()
    {
        try
        {
            Notifications = await notifications.GetUnreadCountAsync();
            Changed?.Invoke();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // keep the last known number
        }
    }

    private async Task RefreshConversationsAsync()
    {
        try
        {
            Conversations = await chat.CountUnreadAsync();
            Changed?.Invoke();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // keep the last known number
        }
    }
}
