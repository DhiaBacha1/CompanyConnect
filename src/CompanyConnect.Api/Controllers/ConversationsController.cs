using CompanyConnect.Application.Chat;
using CompanyConnect.Application.Engagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record ReactToMessageRequest(string? Emoji);

[ApiController]
[Authorize]
[Route("api/conversations")]
public class ConversationsController(IChatService chat) : ControllerBase
{
    private const long MaxUploadBytes = 6 * 1024 * 1024;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ConversationDto>>> List(CancellationToken ct)
        => Ok(await chat.GetConversationsAsync(ct));

    [HttpGet("unread-count")]
    public async Task<ActionResult<int>> UnreadCount(CancellationToken ct) => Ok(await chat.CountUnreadAsync(ct));

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Get(Guid id, CancellationToken ct)
        => this.RunAsync(async () => Ok(await chat.GetConversationAsync(id, ct)));

    [HttpPut("with/{userId:guid}")]
    public Task<IActionResult> Open(Guid userId, CancellationToken ct)
        => this.RunAsync(async () => Ok(await chat.OpenAsync(userId, ct)));

    [HttpGet("{id:guid}/messages")]
    public Task<IActionResult> Messages(
        Guid id, [FromQuery] Guid? before, [FromQuery] int take = 30, CancellationToken ct = default)
        => this.RunAsync(async () => Ok(await chat.GetMessagesAsync(id, before, take, ct)));

    [HttpPost("{id:guid}/messages")]
    [RequestSizeLimit(MaxUploadBytes)]
    public Task<IActionResult> Send(Guid id, [FromForm] string? text, IFormFile? file, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            UploadedImage? image = null;
            if (file is not null)
            {
                using var buffer = new MemoryStream();
                await file.CopyToAsync(buffer, ct);
                image = new UploadedImage(buffer.ToArray(), file.FileName);
            }
            return Ok(await chat.SendAsync(id, text, image, ct));
        });

    [HttpPost("{id:guid}/read")]
    public Task<IActionResult> Read(Guid id, [FromQuery] Guid upTo, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            await chat.MarkReadAsync(id, upTo, ct);
            return NoContent();
        });

    [HttpDelete("messages/{messageId:guid}")]
    public Task<IActionResult> Unsend(Guid messageId, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            await chat.UnsendAsync(messageId, ct);
            return NoContent();
        });

    [HttpPut("messages/{messageId:guid}/reaction")]
    public Task<IActionResult> React(Guid messageId, ReactToMessageRequest request, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            await chat.ReactAsync(messageId, request.Emoji, ct);
            return NoContent();
        });

    // Unlike the photos of posts, these need a signed-in member of the conversation.
    [HttpGet("messages/{messageId:guid}/image")]
    public Task<IActionResult> Image(Guid messageId, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            var image = await chat.GetImageAsync(messageId, ct);
            Response.Headers.CacheControl = "no-store";
            return File(image.Data, image.ContentType);
        });
}
