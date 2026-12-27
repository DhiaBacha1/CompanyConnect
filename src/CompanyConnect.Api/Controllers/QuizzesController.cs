using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Quizzes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyConnect.Api.Controllers;

public record SubmitQuizRequest(List<QuizAnswerCommand> Answers);

[ApiController]
[Authorize]
[Route("api/quizzes")]
public class QuizzesController(IQuizService quizzes) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<QuizSummaryDto>> List(CancellationToken ct) => quizzes.GetQuizzesAsync(ct);

    [HttpGet("leaderboard")]
    public Task<LeaderboardDto> Leaderboard([FromQuery] string period = "month", CancellationToken ct = default)
        => quizzes.GetLeaderboardAsync(!string.Equals(period, "all", StringComparison.OrdinalIgnoreCase), ct);

    [HttpGet("{id:guid}")]
    public Task<IActionResult> Get(Guid id, CancellationToken ct)
        => this.RunAsync(async () => Ok(await quizzes.GetQuizAsync(id, ct)));

    [HttpPost]
    public Task<IActionResult> Create(CreateQuizCommand command, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            var id = await quizzes.CreateAsync(command, ct);
            return CreatedAtAction(nameof(Get), new { id }, new { id });
        });

    [HttpDelete("{id:guid}")]
    public Task<IActionResult> Delete(Guid id, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            await quizzes.DeleteAsync(id, User.IsInRole(AppRoles.Admin), ct);
            return NoContent();
        });

    [HttpPost("{id:guid}/start")]
    public Task<IActionResult> Start(Guid id, CancellationToken ct)
        => this.RunAsync(async () => Ok(await quizzes.StartAsync(id, ct)));

    [HttpPost("{id:guid}/submit")]
    public Task<IActionResult> Submit(Guid id, SubmitQuizRequest request, CancellationToken ct)
        => this.RunAsync(async () =>
        {
            await quizzes.SubmitAsync(id, request.Answers ?? [], ct);
            return Ok(await quizzes.GetQuizAsync(id, ct));
        });
}
