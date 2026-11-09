using CompanyConnect.Application.Groups;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record CreateGroupRequest(string Name, string Description, bool IsPublic);

[ApiController]
[Route("api/groups")]
public class GroupsController(
    CreateGroupHandler create,
    GetGroupsHandler get,
    GetGroupHandler getById,
    JoinGroupHandler join) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<GroupDto>> Create(CreateGroupRequest req, CancellationToken ct)
    {
        try
        {
            var dto = await create.HandleAsync(
                new CreateGroupCommand(req.Name, req.Description, req.IsPublic), ct);
            return CreatedAtAction(nameof(Get), new { }, dto);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet]
    public Task<IReadOnlyList<GroupDto>> Get(CancellationToken ct = default)
        => get.HandleAsync(ct);

    [HttpGet("{groupId:guid}")]
    public async Task<ActionResult<GroupDto>> GetById(Guid groupId, CancellationToken ct)
    {
        try
        {
            return Ok(await getById.HandleAsync(groupId, ct));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpPost("{groupId:guid}/join")]
    public async Task<ActionResult<GroupDto>> Join(Guid groupId, CancellationToken ct)
    {
        try
        {
            return Ok(await join.HandleAsync(groupId, ct));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }
}
