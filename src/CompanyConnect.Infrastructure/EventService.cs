using CompanyConnect.Application.Events;
using CompanyConnect.Application.Notifications;
using CompanyConnect.Application.Posts;
using CompanyConnect.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CompanyConnect.Infrastructure;

public sealed class EventService(
    AppDbContext db,
    ICurrentUser currentUser,
    INotificationService notifications,
    TimeProvider clock) : IEventService
{
    private const int MaxRangeDays = 62;
    private const int MaxEvents = 500;
    private const int MaxAttendees = 200;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // =====================================================================
    //  Reading
    // =====================================================================

    public async Task<IReadOnlyList<EventDto>> GetEventsAsync(
        DateTime from, DateTime to, CancellationToken ct = default)
    {
        from = EventRules.ToUtc(from);
        to = EventRules.ToUtc(to);
        if (to <= from || (to - from).TotalDays > MaxRangeDays)
            throw new ArgumentException($"Choose a period of 1 to {MaxRangeDays} days.");

        return await Project(VisibleEvents()
                .Where(e => e.StartsAt < to && e.EndsAt > from)
                .OrderBy(e => e.StartsAt).ThenBy(e => e.Title)
                .Take(MaxEvents))
            .ToListAsync(ct);
    }

    public async Task<EventDetailsDto> GetEventAsync(Guid eventId, CancellationToken ct = default)
    {
        var found = await GetDtoAsync(eventId, ct);
        var attendees = await db.EventAttendees.AsNoTracking()
            .Where(a => a.EventId == eventId && a.Response != EventResponse.Declined)
            .OrderBy(a => a.RespondedAt)
            .Take(MaxAttendees)
            .Select(a => new EventAttendeeDto(a.UserId, a.User!.DisplayName, a.Response))
            .ToListAsync(ct);
        return new EventDetailsDto(found, attendees);
    }

    // =====================================================================
    //  Organizing
    // =====================================================================

    public async Task<EventDto> CreateAsync(SaveEventCommand command, CancellationToken ct = default)
    {
        var clean = EventRules.Validate(command, Now);
        var userId = currentUser.UserId;
        if (clean.GroupId is not null &&
            !await db.GroupMembers.AnyAsync(m => m.GroupId == clean.GroupId && m.UserId == userId, ct))
            throw new UnauthorizedAccessException("Only members of the group can add an event to it.");

        var created = new SocialEvent
        {
            OrganizerId = userId,
            GroupId = clean.GroupId,
            Title = clean.Title,
            Description = clean.Description!,
            Location = clean.Location!,
            StartsAt = clean.StartsAt,
            EndsAt = clean.EndsAt,
            CreatedAt = Now
        };
        db.SocialEvents.Add(created);
        db.EventAttendees.Add(NewAttendee(created, userId, EventResponse.Going));   // the organizer attends
        await db.SaveChangesAsync(ct);
        return await GetDtoAsync(created.Id, ct);
    }

    public async Task<EventDto> UpdateAsync(Guid eventId, SaveEventCommand command, CancellationToken ct = default)
    {
        var existing = await VisibleEvents().AsTracking().FirstOrDefaultAsync(e => e.Id == eventId, ct)
            ?? throw NotFound();
        if (existing.OrganizerId != currentUser.UserId)
            throw new UnauthorizedAccessException("Only the organizer can edit this event.");

        var clean = EventRules.Validate(command, Now);
        var rescheduled = existing.StartsAt != clean.StartsAt;
        var worthTelling = rescheduled || existing.EndsAt != clean.EndsAt || existing.Location != clean.Location;

        existing.Title = clean.Title;
        existing.Description = clean.Description!;
        existing.Location = clean.Location!;
        existing.StartsAt = clean.StartsAt;
        existing.EndsAt = clean.EndsAt;
        if (rescheduled)
        {
            // A new date deserves a new reminder, unless it is so close that this update is the reminder.
            DateTime? alreadyTold = StartsSoon(existing) ? Now : null;
            foreach (var attendee in await db.EventAttendees.Where(a => a.EventId == eventId).ToListAsync(ct))
                attendee.ReminderSentAt = alreadyTold;
        }
        await db.SaveChangesAsync(ct);

        if (worthTelling)
            await NotifyAttendeesAsync(await InterestedUsersAsync(eventId, ct),
                $"The date or place of “{existing.Title}” has changed.", $"/events/{eventId}", ct);
        return await GetDtoAsync(eventId, ct);
    }

    public async Task DeleteAsync(Guid eventId, bool asAdmin, CancellationToken ct = default)
    {
        // An administrator can remove any event, even one of a private group they do not belong to.
        var events = asAdmin ? db.SocialEvents : VisibleEvents().AsTracking();
        var existing = await events.FirstOrDefaultAsync(e => e.Id == eventId, ct) ?? throw NotFound();
        if (!asAdmin && existing.OrganizerId != currentUser.UserId)
            throw new UnauthorizedAccessException("Only the organizer can cancel this event.");

        var interested = existing.EndsAt > Now ? await InterestedUsersAsync(eventId, ct) : [];
        db.SocialEvents.Remove(existing);   // its attendees are deleted with it
        await db.SaveChangesAsync(ct);

        await NotifyAttendeesAsync(interested, $"“{existing.Title}” has been cancelled.", null, ct);
    }

    // =====================================================================
    //  Attending
    // =====================================================================

    public async Task RespondAsync(Guid eventId, EventResponse response, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(response))
            throw new ArgumentException("Unknown response.");
        var target = await VisibleEvents().FirstOrDefaultAsync(e => e.Id == eventId, ct) ?? throw NotFound();
        if (target.EndsAt <= Now)
            throw new ArgumentException("This event is over.");

        var userId = currentUser.UserId;
        var existing = await db.EventAttendees
            .FirstOrDefaultAsync(a => a.EventId == eventId && a.UserId == userId, ct);
        if (existing is null)
        {
            db.EventAttendees.Add(NewAttendee(target, userId, response));
        }
        else
        {
            existing.Response = response;
            existing.RespondedAt = Now;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> SendRemindersAsync(CancellationToken ct = default)
    {
        var now = Now;
        var limit = now + EventRules.ReminderLeadTime;
        // People who left a private group no longer hear about its events.
        var due = await db.EventAttendees
            .Include(a => a.Event)
            .Where(a => a.ReminderSentAt == null
                && a.Response != EventResponse.Declined
                && a.Event!.StartsAt > now && a.Event.StartsAt <= limit
                && (a.Event.GroupId == null
                    || db.Groups.Any(g => g.Id == a.Event.GroupId && g.IsPublic)
                    || db.GroupMembers.Any(m => m.GroupId == a.Event.GroupId && m.UserId == a.UserId)))
            .OrderBy(a => a.Event!.StartsAt)
            .Take(500)
            .ToListAsync(ct);
        if (due.Count == 0)
            return 0;

        // Marked first: after a failure, a missing reminder is better than one repeated for ever.
        foreach (var attendee in due)
            attendee.ReminderSentAt = now;
        await db.SaveChangesAsync(ct);

        foreach (var attendee in due)
            await notifications.NotifyAsync(attendee.UserId, NotificationType.Event,
                $"Reminder: “{attendee.Event!.Title}” starts in less than 24 hours.",
                $"/events/{attendee.EventId}", ct);
        return due.Count;
    }

    // =====================================================================
    //  Helpers
    // =====================================================================

    // Same rule as posts: open to everyone, in a public group, or in a group the user belongs to.
    private IQueryable<SocialEvent> VisibleEvents()
    {
        var userId = currentUser.UserId;
        return db.SocialEvents.AsNoTracking().Where(e =>
            e.GroupId == null ||
            db.Groups.Any(g => g.Id == e.GroupId && g.IsPublic) ||
            db.GroupMembers.Any(m => m.GroupId == e.GroupId && m.UserId == userId));
    }

    private IQueryable<EventDto> Project(IQueryable<SocialEvent> events)
    {
        var userId = currentUser.UserId;
        return events.Select(e => new EventDto(
            e.Id,
            e.Title,
            e.Description,
            e.Location,
            e.StartsAt,
            e.EndsAt,
            e.OrganizerId,
            e.Organizer!.DisplayName,
            e.GroupId,
            e.Group == null ? null : e.Group.Name,
            db.EventAttendees.Count(a => a.EventId == e.Id && a.Response == EventResponse.Going),
            db.EventAttendees.Count(a => a.EventId == e.Id && a.Response == EventResponse.Maybe),
            db.EventAttendees.Where(a => a.EventId == e.Id && a.UserId == userId)
                .Select(a => (EventResponse?)a.Response).FirstOrDefault()));
    }

    private async Task<EventDto> GetDtoAsync(Guid eventId, CancellationToken ct)
        => await Project(VisibleEvents().Where(e => e.Id == eventId)).FirstOrDefaultAsync(ct) ?? throw NotFound();

    private static KeyNotFoundException NotFound() => new("Event not found.");

    private bool StartsSoon(SocialEvent e) => e.StartsAt <= Now + EventRules.ReminderLeadTime;

    // Someone who answers in the last 24 hours does not need a reminder a few minutes later.
    private EventAttendee NewAttendee(SocialEvent e, Guid userId, EventResponse response) => new()
    {
        EventId = e.Id,
        UserId = userId,
        Response = response,
        RespondedAt = Now,
        ReminderSentAt = StartsSoon(e) ? Now : null
    };

    private Task<List<Guid>> InterestedUsersAsync(Guid eventId, CancellationToken ct)
        => db.EventAttendees
            .Where(a => a.EventId == eventId && a.Response != EventResponse.Declined)
            .Select(a => a.UserId)
            .ToListAsync(ct);

    private async Task NotifyAttendeesAsync(List<Guid> userIds, string message, string? link, CancellationToken ct)
    {
        foreach (var userId in userIds.Where(id => id != currentUser.UserId))
            await notifications.NotifyAsync(userId, NotificationType.Event, message, link, ct);
    }
}
