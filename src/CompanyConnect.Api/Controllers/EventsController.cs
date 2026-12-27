using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Events;
using CompanyConnect.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record EventResponseRequest(string Response);

[ApiController]
[Authorize]
[Route("api/events")]
public class EventsController(IEventService events) : ControllerBase
{
    [HttpGet]
    public Task<IActionResult> List([FromQuery] DateTime from, [FromQuery] DateTime to, CancellationToken ct)
        => this.RunAsync(async () => Ok(await events.GetEventsAsync(from, to, ct)));

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Get(Guid id, CancellationToken ct)
        => this.RunAsync(async () => Ok(await events.GetEventAsync(id, ct)));

    [HttpPost]
    public Task<IActionResult> Create(SaveEventCommand command, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            var created = await events.CreateAsync(command, ct);
            return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
        });

    [HttpPut("{id:guid}")]
    public Task<IActionResult> Update(Guid id, SaveEventCommand command, CancellationToken ct)
        => this.RunAsync(async () => Ok(await events.UpdateAsync(id, command, ct)));

    [HttpDelete("{id:guid}")]
    public Task<IActionResult> Delete(Guid id, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            await events.DeleteAsync(id, User.IsInRole(AppRoles.Admin), ct);
            return NoContent();
        });

    [HttpPut("{id:guid}/response")]
    public Task<IActionResult> Respond(Guid id, EventResponseRequest request, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            if (!Enum.TryParse<EventResponse>(request.Response, true, out var response))
                throw new ArgumentException("Unknown response.");
            await events.RespondAsync(id, response, ct);
            return NoContent();
        });
}
