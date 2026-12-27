using CompanyConnect.Application.Admin;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class EngagementAnalyticsService(AppDbContext db, TimeProvider clock) : IEngagementAnalyticsService
{
    private const int CohortWeeks = 6;

    // One user, one hour: how many things they did, and whether they contributed or only signed in.
    private sealed record Activity(Guid UserId, DateTime Day, int Hour, int Count, bool Contribution);

    public async Task<AdminEngagementDto> GetAsync(int days, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 7, 90);
        var today = clock.GetUtcNow().UtcDateTime.Date;
        var tomorrow = today.AddDays(1);
        var from = today.AddDays(-(days - 1));
        var previousFrom = from.AddDays(-days);
        var monthFrom = today.AddDays(-29);
        var firstWeek = Monday(today).AddDays(-7 * (CohortWeeks - 1));
        var loadFrom = new[] { from, monthFrom, firstWeek }.Min();

        var activity = await LoadActivityAsync(loadFrom, tomorrow, ct);
        // People who left the company no longer count, neither as inactive nor in their department.
        var now = clock.GetUtcNow();
        var deactivated = db.Users.Where(u => u.LockoutEnabled && u.LockoutEnd > now).Select(u => u.Id);
        var people = await db.DomainUsers.AsNoTracking()
            .Where(u => u.Id != DevCurrentUser.DevUserId   // the technical account is not a colleague
                && !deactivated.Contains(u.Id))
            .Select(u => new { u.Id, u.Department, u.CreatedAt })
            .ToListAsync(ct);

        var month = activity.Where(a => a.Day >= monthFrom).ToList();
        var monthly = month.Select(a => a.UserId).ToHashSet();
        var averageDaily = month.Select(a => (a.UserId, a.Day)).Distinct().Count() / 30.0;

        var period = activity.Where(a => a.Day >= from).ToList();
        var active = period.Select(a => a.UserId).ToHashSet();

        var (posts, unanswered, median) = await GetResponsesAsync(from, tomorrow, ct);

        return new AdminEngagementDto(
            days,
            Percent(averageDaily, monthly.Count),
            active.Count,
            period.Where(a => a.Contribution).Select(a => a.UserId).Distinct().Count(),
            people.Count(p => p.CreatedAt < monthFrom && !monthly.Contains(p.Id)),
            posts,
            unanswered,
            median,
            await GetFeaturesAsync(previousFrom, from, tomorrow, ct),
            await GetKudosAsync(from, tomorrow, ct),
            people
                .GroupBy(p => string.IsNullOrWhiteSpace(p.Department) ? "Unassigned" : p.Department)
                .Select(g => new DepartmentParticipationDto(g.Key, g.Count(), g.Count(p => active.Contains(p.Id))))
                .OrderByDescending(d => d.Users).ThenBy(d => d.Department)
                .Take(10)
                .ToList(),
            BuildCohorts(people.Select(p => (p.Id, p.CreatedAt)), activity, firstWeek, today),
            BuildHeatmap(period));
    }

    public static DateTime Monday(DateTime day) => day.Date.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    private static int Percent(double part, int whole) => whole == 0 ? 0 : (int)Math.Round(100 * part / whole);

    private async Task<List<Activity>> LoadActivityAsync(DateTime from, DateTime to, CancellationToken ct)
    {
        var result = new List<Activity>();

        async Task AddAsync<T>(IQueryable<T> source,
            System.Linq.Expressions.Expression<Func<T, UserMoment>> selector, bool contribution)
        {
            var rows = await source.Select(selector)
                .Where(x => x.At >= from && x.At < to)
                .GroupBy(x => new { x.UserId, Day = x.At.Date, x.At.Hour })
                .Select(g => new { g.Key.UserId, g.Key.Day, g.Key.Hour, Count = g.Count() })
                .ToListAsync(ct);
            result.AddRange(rows.Select(r => new Activity(r.UserId, r.Day, r.Hour, r.Count, contribution)));
        }

        await AddAsync(db.ActivityEvents, e => new UserMoment { UserId = e.UserId, At = e.CreatedAt }, false);
        await AddAsync(db.Posts, p => new UserMoment { UserId = p.AuthorId, At = p.CreatedAt }, true);
        await AddAsync(db.Comments, c => new UserMoment { UserId = c.AuthorId, At = c.CreatedAt }, true);
        await AddAsync(db.Reactions, r => new UserMoment { UserId = r.UserId, At = r.CreatedAt }, true);
        await AddAsync(db.Kudos, k => new UserMoment { UserId = k.SenderId, At = k.CreatedAt }, true);
        await AddAsync(db.PollVotes, v => new UserMoment { UserId = v.UserId, At = v.VotedAt }, true);
        await AddAsync(db.EventAttendees, a => new UserMoment { UserId = a.UserId, At = a.RespondedAt }, true);
        await AddAsync(db.QuizAttempts, q => new UserMoment { UserId = q.UserId, At = q.StartedAt }, true);
        return result;
    }

    private sealed class UserMoment
    {
        public Guid UserId { get; init; }
        public DateTime At { get; init; }
    }

    private async Task<(int Posts, int Unanswered, int? MedianMinutes)> GetResponsesAsync(
        DateTime from, DateTime to, CancellationToken ct)
    {
        var posts = await db.Posts
            .Where(p => p.CreatedAt >= from && p.CreatedAt < to && !p.IsHidden)
            .Select(p => new
            {
                p.CreatedAt,
                FirstComment = db.Comments.Where(c => c.PostId == p.Id && c.AuthorId != p.AuthorId)
                    .Min(c => (DateTime?)c.CreatedAt),
                FirstReaction = db.Reactions.Where(r => r.PostId == p.Id && r.UserId != p.AuthorId)
                    .Min(r => (DateTime?)r.CreatedAt)
            })
            .ToListAsync(ct);

        var delays = posts
            .Select(p => new[] { p.FirstComment, p.FirstReaction }.Min() - p.CreatedAt)
            .Where(d => d is not null)
            .Select(d => Math.Max(0, d!.Value.TotalMinutes))
            .Order()
            .ToList();
        int? median = delays.Count == 0 ? null
            : (int)Math.Round((delays[(delays.Count - 1) / 2] + delays[delays.Count / 2]) / 2);
        return (posts.Count, posts.Count - delays.Count, median);
    }

    private async Task<IReadOnlyList<FeatureUsageDto>> GetFeaturesAsync(
        DateTime previousFrom, DateTime from, DateTime to, CancellationToken ct)
    {
        async Task<FeatureUsageDto> CountAsync(string name, IQueryable<DateTime> dates) => new(
            name,
            await dates.CountAsync(d => d >= from && d < to, ct),
            await dates.CountAsync(d => d >= previousFrom && d < from, ct));

        return
        [
            await CountAsync("Kudos sent", db.Kudos.Select(k => k.CreatedAt)),
            await CountAsync("Poll votes", db.PollVotes.Select(v => v.VotedAt)),
            await CountAsync("Quizzes finished",
                db.QuizAttempts.Where(a => a.FinishedAt != null).Select(a => a.FinishedAt!.Value)),
            await CountAsync("Event answers", db.EventAttendees.Select(a => a.RespondedAt)),
            await CountAsync("Private messages", db.ChatMessages.Select(m => m.SentAt)),   // how many, never what
            await CountAsync("Posts saved", db.SavedPosts.Select(s => s.SavedAt))
        ];
    }

    private async Task<IReadOnlyList<NamedCountDto>> GetKudosAsync(DateTime from, DateTime to, CancellationToken ct)
        => (await db.Kudos
                .Where(k => k.CreatedAt >= from && k.CreatedAt < to)
                .GroupBy(k => k.Badge)
                .Select(g => new { Badge = g.Key, Count = g.Count() })
                .ToListAsync(ct))
            .OrderByDescending(x => x.Count)
            .Select(x => new NamedCountDto(x.Badge.ToString(), x.Count))
            .ToList();

    private static List<CohortDto> BuildCohorts(
        IEnumerable<(Guid Id, DateTime JoinedAt)> people, List<Activity> activity, DateTime firstWeek, DateTime today)
    {
        var activeWeeks = activity.Select(a => (a.UserId, Week: Monday(a.Day))).ToHashSet();
        var joined = people.ToLookup(p => Monday(p.JoinedAt), p => p.Id);
        return Enumerable.Range(0, CohortWeeks).Select(i =>
        {
            var week = firstWeek.AddDays(7 * i);
            var members = joined[week].ToList();
            return new CohortDto(DateOnly.FromDateTime(week), members.Count,
                Enumerable.Range(0, CohortWeeks)
                    .Select(k => week.AddDays(7 * k))
                    .Select(w => w > today ? (int?)null : members.Count(id => activeWeeks.Contains((id, w))))
                    .ToList());
        }).ToList();
    }

    private static List<IReadOnlyList<int>> BuildHeatmap(List<Activity> activity)
    {
        var grid = Enumerable.Range(0, 7).Select(_ => new int[24]).ToArray();
        foreach (var a in activity)
            grid[((int)a.Day.DayOfWeek + 6) % 7][a.Hour] += a.Count;
        return grid.Select(row => (IReadOnlyList<int>)row).ToList();
    }
}
