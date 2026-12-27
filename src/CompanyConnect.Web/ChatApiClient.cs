using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace CompanyConnect.Web;

public record ConversationDto(
    Guid Id, Guid OtherId, string OtherName, bool OtherOnline, bool CanReply,
    DateTime? OtherReadAt, int Unread, ChatMessageDto? LastMessage);
public record ChatReactionDto(Guid UserId, string Emoji);
public record ChatMessageDto(
    Guid Id, Guid ConversationId, Guid SenderId, string SenderName, string Text, DateTime SentAt,
    bool IsDeleted, bool HasImage, List<ChatReactionDto> Reactions);
public record ChatPageDto(List<ChatMessageDto> Messages, bool HasMore);

public class ChatApiClient(HttpClient http)
{
    public async Task<List<ConversationDto>> GetConversationsAsync()
        => await http.GetFromJsonOrDefaultAsync<List<ConversationDto>>("api/conversations") ?? [];

    public async Task<int> CountUnreadAsync()
        => await http.GetFromJsonOrDefaultAsync<int>("api/conversations/unread-count");

    // Null when the conversation does not exist, or belongs to other people.
    public async Task<ConversationDto?> GetConversationAsync(Guid id)
    {
        try
        {
            return await http.GetFromJsonOrDefaultAsync<ConversationDto>($"api/conversations/{id}");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<(ConversationDto? Conversation, string? Error)> OpenAsync(Guid userId)
    {
        var response = await http.PutAsync($"api/conversations/with/{userId}", null);
        var error = await ReadErrorAsync(response, "Could not open the conversation.");
        return error is null ? (await response.Content.ReadFromJsonOrDefaultAsync<ConversationDto>(), null) : (null, error);
    }

    public Task<ChatPageDto?> GetMessagesAsync(Guid id, Guid? before = null)
        => http.GetFromJsonOrDefaultAsync<ChatPageDto>(
            $"api/conversations/{id}/messages{(before is null ? "" : $"?before={before}")}");

    public async Task<(ChatMessageDto? Message, string? Error)> SendAsync(Guid id, string text, ImageUpload? image)
    {
        using var form = new MultipartFormDataContent { { new StringContent(text), "text" } };
        if (image is not null)
        {
            var file = new ByteArrayContent(image.Data);
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");   // the API checks the bytes
            form.Add(file, "file", image.FileName);
        }
        var response = await http.PostAsync($"api/conversations/{id}/messages", form);
        var error = await ReadErrorAsync(response, "Could not send the message.");
        return error is null ? (await response.Content.ReadFromJsonOrDefaultAsync<ChatMessageDto>(), null) : (null, error);
    }

    public async Task MarkReadAsync(Guid id, Guid upTo)
        => await http.PostAsync($"api/conversations/{id}/read?upTo={upTo}", null);

    // These two return null on success, or an error message.

    public async Task<string?> UnsendAsync(Guid messageId)
        => await ReadErrorAsync(
            await http.DeleteAsync($"api/conversations/messages/{messageId}"), "Could not unsend the message.");

    public async Task<string?> ReactAsync(Guid messageId, string? emoji)
        => await ReadErrorAsync(
            await http.PutAsJsonAsync($"api/conversations/messages/{messageId}/reaction", new { emoji }),
            "Could not save the reaction.");

    public async Task<byte[]?> GetImageAsync(Guid messageId)
    {
        var response = await http.GetAsync($"api/conversations/messages/{messageId}/image");
        return response.IsSuccessStatusCode ? await response.Content.ReadAsByteArrayAsync() : null;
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

// The chat windows at the bottom of the page. On small screens, the Messages page opens instead.
public sealed class ChatWindows(ChatApiClient api, NavigationManager navigation, IJSRuntime js)
{
    private const int MaxOpen = 2;

    public sealed class Window(ConversationDto conversation)
    {
        public ConversationDto Conversation { get; set; } = conversation;
        public bool Minimized { get; set; }
    }

    private readonly List<Window> open = [];

    public IReadOnlyList<Window> Open => open;
    public event Action? Changed;

    // The conversation shown by the Messages page, if any: it needs neither a window nor an alert.
    public Guid? OnPage { get; set; }

    public bool IsMessagesPage => navigation.ToBaseRelativePath(navigation.Uri).StartsWith("messages", StringComparison.OrdinalIgnoreCase);

    // On a small screen the windows are hidden, even when they are open.
    public async Task<bool> IsVisibleAsync(Guid conversationId)
        => OnPage == conversationId
            || (!IsMessagesPage && open.Any(w => w.Conversation.Id == conversationId && !w.Minimized) && await HasRoomAsync());

    // What was typed and not sent, kept when a window is closed, minimized or moved to the Messages page.
    private readonly Dictionary<Guid, (string Text, ImageUpload? Photo)> drafts = [];

    public (string Text, ImageUpload? Photo) GetDraft(Guid conversationId)
        => drafts.TryGetValue(conversationId, out var draft) ? draft : ("", null);

    public void SaveDraft(Guid conversationId, string text, ImageUpload? photo)
    {
        if (text.Length == 0 && photo is null) drafts.Remove(conversationId);
        else drafts[conversationId] = (text, photo);
    }

    public ValueTask<bool> HasRoomAsync() => js.InvokeAsync<bool>("connectUi.hasRoomForChat");

    // Returns null on success, or an error message.
    public async Task<string?> OpenWithAsync(Guid userId)
    {
        try
        {
            var (conversation, error) = await api.OpenAsync(userId);
            if (conversation is not null) await ShowAsync(conversation);
            return error;
        }
        catch (HttpRequestException)
        {
            return "Cannot reach the API. Is it running?";
        }
    }

    public async Task ShowAsync(ConversationDto conversation)
    {
        if (IsMessagesPage || !await HasRoomAsync())
        {
            navigation.NavigateTo($"/messages/{conversation.Id}");
            return;
        }

        var existing = open.Find(w => w.Conversation.Id == conversation.Id);
        if (existing is not null)
        {
            if (existing.Minimized) existing.Conversation = conversation;   // fresh read receipts
            existing.Minimized = false;
        }
        else
        {
            if (open.Count == MaxOpen) open.RemoveAt(0);
            open.Add(new Window(conversation));
        }
        Changed?.Invoke();
    }

    public void Toggle(Window window)
    {
        window.Minimized = !window.Minimized;
        Changed?.Invoke();
    }

    public void Close(Window window)
    {
        open.Remove(window);
        Changed?.Invoke();
    }
}
