using CompanyConnect.Application.Admin;
using CompanyConnect.Application.Engagement;
using CompanyConnect.Application.Insights;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class GroupInsightsService(AppDbContext db, ICurrentUser currentUser) : IGroupInsightsService
{
    // =====================================================================
    //  Statistics of ONE group (its owner, or an administrator)
    // =====================================================================

    public async Task<GroupInsightsDto> GetGroupInsightsAsync(
        Guid groupId, int days, bool asAdmin, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 7, 90);

        var info = await db.Groups.AsNoTracking()
            .Where(g => g.Id == groupId)
            .Select(g => new { g.Name, g.OwnerId })
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Group not found.");
        if (!asAdmin && info.OwnerId != currentUser.UserId)
            throw new UnauthorizedAccessException("Only the group owner can see these statistics.");

        // All dates are UTC calendar days. "periodStart" = first day of the period (today included).
        var today = DateTime.UtcNow.Date;
        var tomorrow = today.AddDays(1);
        var periodStart = today.AddDays(-(days - 1));
        var previousStart = periodStart.AddDays(-days);
        // Enough history for the trends AND for the "active in the last 30 days" figure.
        var windowStart = previousStart < today.AddDays(-29) ? previousStart : today.AddDays(-29);

        // The three kinds of activity of this group (hidden content is left out).
        var posts = db.Posts.AsNoTracking().Where(p => p.GroupId == groupId && !p.IsHidden);
        var comments = (
            from c in db.Comments.AsNoTracking()
            join p in posts on c.PostId equals p.Id
            where !c.IsHidden
            select new { c.PostId, UserId = c.AuthorId, c.CreatedAt });
        var reactions = (
            from r in db.Reactions.AsNoTracking()
            join p in posts on r.PostId equals p.Id
            select new { r.PostId, r.UserId, r.CreatedAt });

        var postRows = await posts
            .Where(p => p.CreatedAt >= windowStart && p.CreatedAt < tomorrow)
            .Select(p => new { p.Id, UserId = p.AuthorId, p.CreatedAt })
            .ToListAsync(ct);
        var commentRows = await comments
            .Where(c => c.CreatedAt >= windowStart && c.CreatedAt < tomorrow)
            .ToListAsync(ct);
        var reactionRows = await reactions
            .Where(r => r.CreatedAt >= windowStart && r.CreatedAt < tomorrow)
            .ToListAsync(ct);

        var activity = postRows.Select(r => (r.UserId, r.CreatedAt))
            .Concat(commentRows.Select(r => (r.UserId, r.CreatedAt)))
            .Concat(reactionRows.Select(r => (r.UserId, r.CreatedAt)))
            .ToList();

        // ---- Members: today, and day by day ------------------------------------------------
        var memberships = await db.GroupMembers.AsNoTracking()
            .Where(m => m.GroupId == groupId)
            .Select(m => new { m.UserId, m.JoinedAt })
            .ToListAsync(ct);
        var departures = await db.GroupDepartures.AsNoTracking()
            .Where(d => d.GroupId == groupId)
            .Select(d => new { d.MemberSince, d.LeftAt })
            .ToListAsync(ct);
        var memberIds = memberships.Select(m => m.UserId).ToHashSet();

        // Joined during the period = current members + people who joined and left since.
        var newMembers =
            memberships.Count(m => m.JoinedAt >= periodStart && m.JoinedAt < tomorrow) +
            departures.Count(d => d.MemberSince >= periodStart && d.MemberSince < tomorrow);
        var leftInPeriod = departures.Count(d => d.LeftAt >= periodStart && d.LeftAt < tomorrow);

        // ---- Trends: this period against the previous one -----------------------------------
        static int Between(IEnumerable<DateTime> dates, DateTime start, DateTime end)
            => dates.Count(d => d >= start && d < end);

        TrendDto Trend(IEnumerable<DateTime> dates)
        {
            var list = dates.ToList();
            return new TrendDto(Between(list, periodStart, tomorrow), Between(list, previousStart, periodStart));
        }

        var postTrend = Trend(postRows.Select(r => r.CreatedAt));
        var commentTrend = Trend(commentRows.Select(r => r.CreatedAt));
        var reactionTrend = Trend(reactionRows.Select(r => r.CreatedAt));

        // ---- Day by day ----------------------------------------------------------------------
        var postsByDay = postRows.GroupBy(r => r.CreatedAt.Date).ToDictionary(g => g.Key, g => g.Count());
        var commentsByDay = commentRows.GroupBy(r => r.CreatedAt.Date).ToDictionary(g => g.Key, g => g.Count());
        var reactionsByDay = reactionRows.GroupBy(r => r.CreatedAt.Date).ToDictionary(g => g.Key, g => g.Count());
        var activeByDay = activity
            .Where(a => memberIds.Contains(a.UserId))
            .GroupBy(a => a.CreatedAt.Date)
            .ToDictionary(g => g.Key, g => g.Select(a => a.UserId).Distinct().Count());

        var daily = new List<GroupDailyPointDto>();
        for (var i = 0; i < days; i++)
        {
            var day = periodStart.AddDays(i);
            var endOfDay = day.AddDays(1);
            daily.Add(new GroupDailyPointDto(
                DateOnly.FromDateTime(day),
                postsByDay.GetValueOrDefault(day),
                commentsByDay.GetValueOrDefault(day),
                reactionsByDay.GetValueOrDefault(day),
                activeByDay.GetValueOrDefault(day),
                // Members at the end of that day, rebuilt from join dates and recorded departures.
                memberships.Count(m => m.JoinedAt < endOfDay) +
                departures.Count(d => d.MemberSince < endOfDay && d.LeftAt >= endOfDay)));
        }

        // ---- Active members (only people who are members today) -------------------------------
        int ActiveSince(DateTime since)
            => activity
                .Where(a => a.CreatedAt >= since && memberIds.Contains(a.UserId))
                .Select(a => a.UserId)
                .Distinct()
                .Count();
        var active7 = ActiveSince(today.AddDays(-6));
        var active30 = ActiveSince(today.AddDays(-29));

        // ---- Best moments (UTC) ---------------------------------------------------------------
        var byHour = new int[24];
        var byWeekday = new int[7];   // Monday first
        foreach (var a in activity.Where(a => a.CreatedAt >= periodStart))
        {
            byHour[a.CreatedAt.Hour]++;
            byWeekday[((int)a.CreatedAt.DayOfWeek + 6) % 7]++;
        }

        // ---- Contributors, hashtags, best posts ------------------------------------------------
        var postsPerUser = postRows.Where(r => r.CreatedAt >= periodStart)
            .GroupBy(r => r.UserId).ToDictionary(g => g.Key, g => g.Count());
        var commentsPerUser = commentRows.Where(r => r.CreatedAt >= periodStart)
            .GroupBy(r => r.UserId).ToDictionary(g => g.Key, g => g.Count());
        var topContributorIds = postsPerUser.Keys.Union(commentsPerUser.Keys)
            .OrderByDescending(id => postsPerUser.GetValueOrDefault(id) + commentsPerUser.GetValueOrDefault(id))
            .Take(5)
            .ToList();

        var tagRows = await (
                from t in db.PostTags.AsNoTracking()
                join p in posts on t.PostId equals p.Id
                where p.CreatedAt >= periodStart && p.CreatedAt < tomorrow
                group t by t.Tag into g
                select new { Tag = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Tag)
            .Take(8)
            .ToListAsync(ct);

        var periodPosts = await posts
            .Where(p => p.CreatedAt >= periodStart && p.CreatedAt < tomorrow)
            .Select(p => new { p.Id, p.AuthorId, p.Content, p.CreatedAt })
            .ToListAsync(ct);
        var reactionsPerPost = reactionRows.GroupBy(r => r.PostId).ToDictionary(g => g.Key, g => g.Count());
        var commentsPerPost = commentRows.GroupBy(r => r.PostId).ToDictionary(g => g.Key, g => g.Count());

        var bestPosts = periodPosts
            .Select(p => (Post: p,
                          Reactions: reactionsPerPost.GetValueOrDefault(p.Id),
                          Comments: commentsPerPost.GetValueOrDefault(p.Id)))
            .Where(x => x.Reactions + x.Comments > 0)
            .OrderByDescending(x => x.Reactions + x.Comments * 2)
            .ThenByDescending(x => x.Post.CreatedAt)
            .Take(5)
            .ToList();

        var averageEngagement = periodPosts.Count == 0
            ? 0
            : Math.Round(
                periodPosts.Sum(p => reactionsPerPost.GetValueOrDefault(p.Id) + commentsPerPost.GetValueOrDefault(p.Id))
                / (double)periodPosts.Count, 1);

        // ---- Silent members: never posted, commented or reacted in this group --------------------
        var everActive = new HashSet<Guid>(await posts.Select(p => p.AuthorId).Distinct().ToListAsync(ct));
        everActive.UnionWith(await comments.Select(c => c.UserId).Distinct().ToListAsync(ct));
        everActive.UnionWith(await reactions.Select(r => r.UserId).Distinct().ToListAsync(ct));

        var silent = memberships
            .Where(m => m.UserId != info.OwnerId && !everActive.Contains(m.UserId))
            .OrderBy(m => m.JoinedAt)
            .ToList();

        // ---- Invitations ------------------------------------------------------------------------
        var invitations = await db.GroupInvitations.AsNoTracking()
            .Where(i => i.GroupId == groupId)
            .GroupBy(i => i.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        int InvitationCount(GroupInvitationStatus status)
            => invitations.Where(i => i.Status == status).Sum(i => i.Count);

        // ---- Names, in one query ----------------------------------------------------------------
        var nameIds = topContributorIds
            .Concat(bestPosts.Select(x => x.Post.AuthorId))
            .Concat(silent.Take(10).Select(m => m.UserId))
            .Distinct()
            .ToList();
        var names = await db.DomainUsers.AsNoTracking()
            .Where(u => nameIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        string NameOf(Guid id) => names.GetValueOrDefault(id, "Unknown user");

        return new GroupInsightsDto(
            groupId,
            info.Name,
            days,
            memberships.Count,
            newMembers,
            leftInPeriod,
            active7,
            active30,
            postTrend,
            commentTrend,
            reactionTrend,
            averageEngagement,
            silent.Count,
            daily,
            byHour,
            byWeekday,
            topContributorIds
                .Select(id => new GroupContributorDto(
                    id, NameOf(id), postsPerUser.GetValueOrDefault(id), commentsPerUser.GetValueOrDefault(id)))
                .ToList(),
            tagRows.Select(t => new TagCountDto(t.Tag, t.Count)).ToList(),
            bestPosts
                .Select(x => new GroupTopPostDto(
                    x.Post.Id, x.Post.AuthorId, NameOf(x.Post.AuthorId),
                    Excerpt(x.Post.Content), x.Post.CreatedAt, x.Reactions, x.Comments))
                .ToList(),
            silent.Take(10).Select(m => new SilentMemberDto(m.UserId, NameOf(m.UserId), m.JoinedAt)).ToList(),
            new InvitationStatsDto(
                invitations.Sum(i => i.Count),
                InvitationCount(GroupInvitationStatus.Accepted),
                InvitationCount(GroupInvitationStatus.Rejected),
                InvitationCount(GroupInvitationStatus.Pending)));
    }

    // =====================================================================
    //  All the groups, for administrators
    // =====================================================================

    public async Task<AdminGroupsOverviewDto> GetAdminOverviewAsync(int days, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 7, 90);
        var today = DateTime.UtcNow.Date;
        var tomorrow = today.AddDays(1);
        var periodStart = today.AddDays(-(days - 1));

        var groups = await db.Groups.AsNoTracking()
            .Select(g => new { g.Id, g.Name, g.IsPublic, g.CreatedAt, OwnerName = g.Owner!.DisplayName })
            .ToListAsync(ct);
        var memberships = await db.GroupMembers.AsNoTracking()
            .Select(m => new { m.GroupId, m.UserId, m.JoinedAt })
            .ToListAsync(ct);

        // Activity of the period, tagged with the group it happened in.
        var postRows = await db.Posts.AsNoTracking()
            .Where(p => p.GroupId != null && !p.IsHidden && p.CreatedAt >= periodStart && p.CreatedAt < tomorrow)
            .Select(p => new { GroupId = p.GroupId ?? Guid.Empty, UserId = p.AuthorId })
            .ToListAsync(ct);
        var commentRows = await (
                from c in db.Comments.AsNoTracking()
                join p in db.Posts.AsNoTracking() on c.PostId equals p.Id
                where p.GroupId != null && !p.IsHidden && !c.IsHidden
                      && c.CreatedAt >= periodStart && c.CreatedAt < tomorrow
                select new { GroupId = p.GroupId ?? Guid.Empty, UserId = c.AuthorId })
            .ToListAsync(ct);
        var reactionRows = await (
                from r in db.Reactions.AsNoTracking()
                join p in db.Posts.AsNoTracking() on r.PostId equals p.Id
                where p.GroupId != null && !p.IsHidden
                      && r.CreatedAt >= periodStart && r.CreatedAt < tomorrow
                select new { GroupId = p.GroupId ?? Guid.Empty, UserId = r.UserId })
            .ToListAsync(ct);

        // Last activity ever, per group.
        var lastPosts = await db.Posts.AsNoTracking()
            .Where(p => p.GroupId != null)
            .GroupBy(p => p.GroupId)
            .Select(g => new { g.Key, At = g.Max(p => p.CreatedAt) })
            .ToListAsync(ct);
        var lastComments = await (
                from c in db.Comments.AsNoTracking()
                join p in db.Posts.AsNoTracking() on c.PostId equals p.Id
                where p.GroupId != null
                group c by p.GroupId into g
                select new { g.Key, At = g.Max(c => c.CreatedAt) })
            .ToListAsync(ct);
        var lastReactions = await (
                from r in db.Reactions.AsNoTracking()
                join p in db.Posts.AsNoTracking() on r.PostId equals p.Id
                where p.GroupId != null
                group r by p.GroupId into g
                select new { g.Key, At = g.Max(r => r.CreatedAt) })
            .ToListAsync(ct);

        // Open reports about the content of each group.
        var postReports = await (
                from r in db.ContentReports.AsNoTracking()
                join p in db.Posts.AsNoTracking() on r.TargetId equals p.Id
                where r.Status == ReportStatus.Open && r.TargetType == ReportTargetType.Post && p.GroupId != null
                group r by p.GroupId into g
                select new { g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var commentReports = await (
                from r in db.ContentReports.AsNoTracking()
                join c in db.Comments.AsNoTracking() on r.TargetId equals c.Id
                join p in db.Posts.AsNoTracking() on c.PostId equals p.Id
                where r.Status == ReportStatus.Open && r.TargetType == ReportTargetType.Comment && p.GroupId != null
                group r by p.GroupId into g
                select new { g.Key, Count = g.Count() })
            .ToListAsync(ct);

        // ---- Put everything together, in memory -------------------------------------------------
        var membersByGroup = memberships.GroupBy(m => m.GroupId).ToDictionary(g => g.Key, g => g.ToList());
        var postsByGroup = postRows.GroupBy(r => r.GroupId).ToDictionary(g => g.Key, g => g.Count());
        var commentsByGroup = commentRows.GroupBy(r => r.GroupId).ToDictionary(g => g.Key, g => g.Count());
        var reactionsByGroup = reactionRows.GroupBy(r => r.GroupId).ToDictionary(g => g.Key, g => g.Count());
        var activeUsersByGroup = postRows.Select(r => (r.GroupId, r.UserId))
            .Concat(commentRows.Select(r => (r.GroupId, r.UserId)))
            .Concat(reactionRows.Select(r => (r.GroupId, r.UserId)))
            .GroupBy(x => x.GroupId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.UserId).ToHashSet());

        var lastActivity = new Dictionary<Guid, DateTime>();
        foreach (var row in lastPosts.Concat(lastComments).Concat(lastReactions))
        {
            if (row.Key is not { } id) continue;
            if (!lastActivity.TryGetValue(id, out var known) || row.At > known)
                lastActivity[id] = row.At;
        }

        var reportsByGroup = new Dictionary<Guid, int>();
        foreach (var row in postReports.Concat(commentReports))
        {
            if (row.Key is not { } id) continue;
            reportsByGroup[id] = reportsByGroup.GetValueOrDefault(id) + row.Count;
        }

        var rows = groups.Select(g =>
        {
            var members = membersByGroup.GetValueOrDefault(g.Id) ?? [];
            var memberIds = members.Select(m => m.UserId).ToHashSet();
            var postCount = postsByGroup.GetValueOrDefault(g.Id);
            var commentCount = commentsByGroup.GetValueOrDefault(g.Id);
            var reactionCount = reactionsByGroup.GetValueOrDefault(g.Id);
            var activeMembers = activeUsersByGroup.GetValueOrDefault(g.Id)?.Count(u => memberIds.Contains(u)) ?? 0;

            // Dormant: nothing happened during the period. Quiet: fewer than 1 member in 5 took part.
            var health = postCount + commentCount + reactionCount == 0
                ? "Dormant"
                : members.Count > 0 && activeMembers * 5 < members.Count ? "Quiet" : "Active";

            return new AdminGroupRowDto(
                g.Id,
                g.Name,
                g.IsPublic,
                g.OwnerName,
                g.CreatedAt,
                members.Count,
                members.Count(m => m.JoinedAt >= periodStart),
                postCount,
                commentCount,
                reactionCount,
                activeMembers,
                reportsByGroup.GetValueOrDefault(g.Id),
                lastActivity.TryGetValue(g.Id, out var last) ? last : null,
                health);
        })
            .OrderByDescending(r => r.Posts + r.Comments + r.Reactions)
            .ThenByDescending(r => r.Members)
            .ThenBy(r => r.Name)
            .ToList();

        return new AdminGroupsOverviewDto(
            days,
            rows.Count,
            rows.Count(r => r.IsPublic),
            rows.Count(r => !r.IsPublic),
            rows.Count(r => r.Health == "Active"),
            rows.Count(r => r.Health == "Quiet"),
            rows.Count(r => r.Health == "Dormant"),
            rows.Count(r => r.OpenReports > 0),
            memberships.Count,
            rows);
    }

    // One line, at most 140 characters.
    private static string Excerpt(string content)
    {
        var line = content.ReplaceLineEndings(" ").Trim();
        return line.Length > 140 ? line[..140] + "…" : line;
    }
}