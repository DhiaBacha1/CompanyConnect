using CompanyConnect.Application.Chat;
using CompanyConnect.Application.Admin;
using CompanyConnect.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class AdminService(
    AppDbContext db,
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole<Guid>> roles,
    ILiveSessions sessions) : IAdminService
{
    public async Task<AdminOverviewDto> GetOverviewAsync(int days, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 7, 90);

        // All dates are UTC calendar days. "from" = first day of the window (today included).
        var today = DateTime.UtcNow.Date;
        var tomorrow = today.AddDays(1);
        var from = today.AddDays(-(days - 1));
        var previousFrom = from.AddDays(-days);

        // ---- Totals --------------------------------------------------------------
        var totalUsers = await db.DomainUsers.CountAsync(ct);
        var totalPosts = await db.Posts.CountAsync(ct);
        var totalComments = await db.Comments.CountAsync(ct);
        var totalReactions = await db.Reactions.CountAsync(ct);
        var totalGroups = await db.Groups.CountAsync(ct);

        // ---- Per-day counts over the current AND previous period (one query each) ---
        var newUsersByDay = await db.DomainUsers
            .Where(u => u.CreatedAt >= previousFrom && u.CreatedAt < tomorrow)
            .GroupBy(u => u.CreatedAt.Date)
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Day, x => x.Count, ct);
        var postsByDay = await db.Posts
            .Where(p => p.CreatedAt >= previousFrom && p.CreatedAt < tomorrow)
            .GroupBy(p => p.CreatedAt.Date)
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Day, x => x.Count, ct);
        var commentsByDay = await db.Comments
            .Where(c => c.CreatedAt >= previousFrom && c.CreatedAt < tomorrow)
            .GroupBy(c => c.CreatedAt.Date)
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Day, x => x.Count, ct);
        var reactionsByDay = await db.Reactions
            .Where(r => r.CreatedAt >= previousFrom && r.CreatedAt < tomorrow)
            .GroupBy(r => r.CreatedAt.Date)
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Day, x => x.Count, ct);

        static int Sum(Dictionary<DateTime, int> map, DateTime start, DateTime end)
            => map.Where(kv => kv.Key >= start && kv.Key < end).Sum(kv => kv.Value);

        TrendDto Trend(Dictionary<DateTime, int> map)
            => new(Sum(map, from, tomorrow), Sum(map, previousFrom, from));

        // ---- Active users: anyone who logged in, posted, commented or reacted that day ----
        var activeFrom = today.AddDays(-(Math.Max(days, 30) - 1));
        var activePairs = new HashSet<(Guid UserId, DateTime Day)>();

        foreach (var x in await db.ActivityEvents
                     .Where(e => e.CreatedAt >= activeFrom && e.CreatedAt < tomorrow)
                     .Select(e => new { e.UserId, Day = e.CreatedAt.Date }).Distinct().ToListAsync(ct))
            activePairs.Add((x.UserId, x.Day));
        foreach (var x in await db.Posts
                     .Where(p => p.CreatedAt >= activeFrom && p.CreatedAt < tomorrow)
                     .Select(p => new { UserId = p.AuthorId, Day = p.CreatedAt.Date }).Distinct().ToListAsync(ct))
            activePairs.Add((x.UserId, x.Day));
        foreach (var x in await db.Comments
                     .Where(c => c.CreatedAt >= activeFrom && c.CreatedAt < tomorrow)
                     .Select(c => new { UserId = c.AuthorId, Day = c.CreatedAt.Date }).Distinct().ToListAsync(ct))
            activePairs.Add((x.UserId, x.Day));
        foreach (var x in await db.Reactions
                     .Where(r => r.CreatedAt >= activeFrom && r.CreatedAt < tomorrow)
                     .Select(r => new { UserId = r.UserId, Day = r.CreatedAt.Date }).Distinct().ToListAsync(ct))
            activePairs.Add((x.UserId, x.Day));

        int DistinctActive(DateTime since)
            => activePairs.Where(p => p.Day >= since).Select(p => p.UserId).Distinct().Count();

        var activeByDay = activePairs
            .GroupBy(p => p.Day)
            .ToDictionary(g => g.Key, g => g.Select(p => p.UserId).Distinct().Count());

        // ---- Daily series for the charts ----------------------------------------------
        var daily = new List<DailyPointDto>();
        for (var i = 0; i < days; i++)
        {
            var day = from.AddDays(i);
            daily.Add(new DailyPointDto(
                DateOnly.FromDateTime(day),
                activeByDay.GetValueOrDefault(day),
                newUsersByDay.GetValueOrDefault(day),
                postsByDay.GetValueOrDefault(day),
                commentsByDay.GetValueOrDefault(day),
                reactionsByDay.GetValueOrDefault(day)));
        }

        // ---- Lookups used by the rankings ----------------------------------------------
        var people = await db.DomainUsers.AsNoTracking()
            .Select(u => new { u.Id, u.DisplayName, u.Department })
            .ToListAsync(ct);
        var peopleById = people.ToDictionary(p => p.Id);

        var postCounts = await db.Posts
            .Where(p => p.CreatedAt >= from && p.CreatedAt < tomorrow)
            .GroupBy(p => p.AuthorId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);
        var commentCounts = await db.Comments
            .Where(c => c.CreatedAt >= from && c.CreatedAt < tomorrow)
            .GroupBy(c => c.AuthorId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);

        // ---- Top contributors -----------------------------------------------------------
        var topContributors = postCounts.Keys.Union(commentCounts.Keys)
            .Where(peopleById.ContainsKey)
            .Select(id => new ContributorDto(
                id,
                peopleById[id].DisplayName,
                peopleById[id].Department,
                postCounts.GetValueOrDefault(id),
                commentCounts.GetValueOrDefault(id)))
            .OrderByDescending(c => c.Posts + c.Comments)
            .ThenBy(c => c.DisplayName)
            .Take(5)
            .ToList();

        // ---- Departments ----------------------------------------------------------------
        static string DeptName(string? d) => string.IsNullOrWhiteSpace(d) ? "Unassigned" : d;

        var departments = people
            .GroupBy(p => DeptName(p.Department))
            .Select(g => new DepartmentStatDto(
                g.Key,
                g.Count(),
                g.Sum(p => postCounts.GetValueOrDefault(p.Id)),
                g.Sum(p => commentCounts.GetValueOrDefault(p.Id))))
            .OrderByDescending(d => d.Posts + d.Comments)
            .ThenByDescending(d => d.Users)
            .Take(8)
            .ToList();

        // ---- Top groups -----------------------------------------------------------------
        var groupPosts = await db.Posts
            .Where(p => p.GroupId != null && p.CreatedAt >= from && p.CreatedAt < tomorrow)
            .GroupBy(p => p.GroupId)
            .Select(g => new { GroupId = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var memberCounts = await db.GroupMembers
            .GroupBy(m => m.GroupId)
            .Select(g => new { GroupId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.GroupId, x => x.Count, ct);
        var groupNames = await db.Groups.AsNoTracking()
            .Select(g => new { g.Id, g.Name })
            .ToDictionaryAsync(g => g.Id, g => g.Name, ct);

        var topGroups = groupNames
            .Select(g => new GroupActivityDto(
                g.Key,
                g.Value,
                memberCounts.GetValueOrDefault(g.Key),
                groupPosts.FirstOrDefault(x => x.GroupId == g.Key)?.Count ?? 0))
            .OrderByDescending(g => g.Posts)
            .ThenByDescending(g => g.Members)
            .Take(5)
            .ToList();

        return new AdminOverviewDto(
            days,
            totalUsers, totalPosts, totalComments, totalReactions, totalGroups,
            DistinctActive(today),
            DistinctActive(today.AddDays(-6)),
            DistinctActive(today.AddDays(-29)),
            Trend(newUsersByDay), Trend(postsByDay), Trend(commentsByDay), Trend(reactionsByDay),
            daily, topGroups, topContributors, departments);
    }

    public async Task<PagedResult<AdminUserDto>> GetUsersAsync(
        string? search, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 5, 50);

        var query = db.DomainUsers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u =>
                u.DisplayName.Contains(term) ||
                u.Email.Contains(term) ||
                u.Department.Contains(term) ||
                u.JobTitle.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var pageUsers = await query
            .OrderBy(u => u.DisplayName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        var ids = pageUsers.Select(u => u.Id).ToList();

        var postCounts = await db.Posts
            .Where(p => ids.Contains(p.AuthorId))
            .GroupBy(p => p.AuthorId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);

        var lastSeen = await db.ActivityEvents
            .Where(e => ids.Contains(e.UserId))
            .GroupBy(e => e.UserId)
            .Select(g => new { UserId = g.Key, Last = g.Max(e => e.CreatedAt) })
            .ToDictionaryAsync(x => x.UserId, x => x.Last, ct);

        var adminRoleId = await db.Roles
            .Where(r => r.Name == AppRoles.Admin)
            .Select(r => r.Id)
            .FirstOrDefaultAsync(ct);
        var adminIds = (await db.UserRoles
                .Where(ur => ur.RoleId == adminRoleId && ids.Contains(ur.UserId))
                .Select(ur => ur.UserId)
                .ToListAsync(ct))
            .ToHashSet();

        var lockouts = await db.Users
    .Where(u => ids.Contains(u.Id))
    .Select(u => new { u.Id, u.LockoutEnabled, u.LockoutEnd })
    .ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var deactivatedIds = lockouts
            .Where(l => l.LockoutEnabled && l.LockoutEnd > now)
            .Select(l => l.Id)
            .ToHashSet();

        var items = pageUsers.Select(u => new AdminUserDto(
            u.Id,
            u.DisplayName,
            u.Email,
            u.Department,
            u.JobTitle,
            u.CreatedAt,
            lastSeen.TryGetValue(u.Id, out var seen) ? seen : null,
            postCounts.GetValueOrDefault(u.Id),
            adminIds.Contains(u.Id),
            deactivatedIds.Contains(u.Id))).ToList();


        return new PagedResult<AdminUserDto>(items, total, page, pageSize);
    }

    public async Task SetActiveAsync(Guid userId, bool isActive, Guid actingAdminId, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("User not found.");

        IdentityResult result;
        if (isActive)
        {
            result = await users.SetLockoutEndDateAsync(user, null);
        }
        else
        {
            if (userId == actingAdminId)
                throw new ArgumentException("You cannot deactivate your own account.");
            if (await users.IsInRoleAsync(user, AppRoles.Admin))
                throw new ArgumentException("Remove the administrator role first, then deactivate this account.");

            await users.SetLockoutEnabledAsync(user, true);
            result = await users.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
        }

        if (!result.Succeeded)
            throw new ArgumentException(string.Join(" ", result.Errors.Select(e => e.Description)));
        if (!isActive)
            sessions.Close(userId);   // the API already refuses their requests; end the live updates too
    }

    public async Task SetAdminAsync(Guid userId, bool isAdmin, CancellationToken ct = default)
    {
        var user = await users.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("User not found.");

        if (!await roles.RoleExistsAsync(AppRoles.Admin))
            await roles.CreateAsync(new IdentityRole<Guid>(AppRoles.Admin) { Id = Guid.NewGuid() });

        var alreadyAdmin = await users.IsInRoleAsync(user, AppRoles.Admin);
        if (isAdmin && !alreadyAdmin)
        {
            var result = await users.AddToRoleAsync(user, AppRoles.Admin);
            if (!result.Succeeded)
                throw new ArgumentException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }
        else if (!isAdmin && alreadyAdmin)
        {
            var admins = await users.GetUsersInRoleAsync(AppRoles.Admin);
            if (admins.Count <= 1)
                throw new ArgumentException("There must be at least one administrator.");

            var result = await users.RemoveFromRoleAsync(user, AppRoles.Admin);
            if (!result.Succeeded)
                throw new ArgumentException(string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}