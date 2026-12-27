using CompanyConnect.Application.Events;
using CompanyConnect.Application.Home;
using CompanyConnect.Application.Posts;
using CompanyConnect.Application.Quizzes;
using CompanyConnect.Application.Recognition;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class HomeService(
    AppDbContext db,
    ICurrentUser currentUser,
    IEventService events,
    IKudosService kudos,
    IQuizService quizzes,
    TimeProvider clock) : IHomeService
{
    private const int NewColleagueDays = 30;

    public async Task<HomeDto> GetAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var since = now.UtcDateTime.AddDays(-NewColleagueDays);
        var me = currentUser.UserId;
        var deactivated = db.Users.Where(u => u.LockoutEnabled && u.LockoutEnd > now).Select(u => u.Id);

        var colleagues = await db.DomainUsers.AsNoTracking()
            .Where(u => u.CreatedAt >= since && u.Id != me && u.Id != DevCurrentUser.DevUserId
                && !deactivated.Contains(u.Id))
            .OrderByDescending(u => u.CreatedAt)
            .Take(5)
            .Select(u => new NewColleagueDto(u.Id, u.DisplayName, u.JobTitle, u.Department, u.CreatedAt))
            .ToListAsync(ct);

        return new HomeDto(
            (await events.GetEventsAsync(now.UtcDateTime, now.UtcDateTime.AddDays(30), ct)).Take(3).ToList(),
            colleagues,
            (await kudos.GetWallAsync(null, 1, 3, ct)).Items,
            (await quizzes.GetLeaderboardAsync(true, ct)).Top.FirstOrDefault());
    }
}
