using CompanyConnect.Domain.Entities;

namespace CompanyConnect.Application.Events;

public record EventDto(
    Guid Id,
    string Title,
    string Description,
    string Location,
    DateTime StartsAt,
    DateTime EndsAt,
    Guid OrganizerId,
    string OrganizerName,
    Guid? GroupId,
    string? GroupName,
    int GoingCount,
    int MaybeCount,
    EventResponse? MyResponse);

public record EventAttendeeDto(Guid UserId, string DisplayName, EventResponse Response);
public record EventDetailsDto(EventDto Event, IReadOnlyList<EventAttendeeDto> Attendees);

// GroupId is only read when the event is created: an event does not move to another group.
public record SaveEventCommand(
    string Title, string? Description, string? Location, DateTime StartsAt, DateTime EndsAt, Guid? GroupId = null);

public interface IEventService
{
    Task<IReadOnlyList<EventDto>> GetEventsAsync(DateTime from, DateTime to, CancellationToken ct = default);
    Task<EventDetailsDto> GetEventAsync(Guid eventId, CancellationToken ct = default);
    Task<EventDto> CreateAsync(SaveEventCommand command, CancellationToken ct = default);
    Task<EventDto> UpdateAsync(Guid eventId, SaveEventCommand command, CancellationToken ct = default);
    Task DeleteAsync(Guid eventId, bool asAdmin, CancellationToken ct = default);
    Task RespondAsync(Guid eventId, EventResponse response, CancellationToken ct = default);

    // Notifies the people who said yes or maybe to an event that starts soon. Returns how many were notified.
    Task<int> SendRemindersAsync(CancellationToken ct = default);
}

public static class EventRules
{
    public const int MaxTitleLength = 150;
    public const int MaxDescriptionLength = 2000;
    public const int MaxLocationLength = 200;
    public static readonly TimeSpan MaxDuration = TimeSpan.FromDays(31);
    public static readonly TimeSpan ReminderLeadTime = TimeSpan.FromHours(24);

    // Returns a trimmed copy with UTC dates, or throws ArgumentException.
    public static SaveEventCommand Validate(SaveEventCommand command, DateTime utcNow)
    {
        var clean = command with
        {
            Title = command.Title?.Trim() ?? "",
            Description = command.Description?.Trim() ?? "",
            Location = command.Location?.Trim() ?? "",
            StartsAt = ToUtc(command.StartsAt),
            EndsAt = ToUtc(command.EndsAt)
        };

        if (clean.Title.Length == 0)
            throw new ArgumentException("The event needs a title.");
        if (clean.Title.Length > MaxTitleLength)
            throw new ArgumentException($"The title cannot exceed {MaxTitleLength} characters.");
        if (clean.Description!.Length > MaxDescriptionLength)
            throw new ArgumentException($"The description cannot exceed {MaxDescriptionLength} characters.");
        if (clean.Location!.Length > MaxLocationLength)
            throw new ArgumentException($"The location cannot exceed {MaxLocationLength} characters.");
        if (clean.EndsAt <= clean.StartsAt)
            throw new ArgumentException("The event must end after it starts.");
        if (clean.EndsAt - clean.StartsAt > MaxDuration)
            throw new ArgumentException($"An event cannot last more than {MaxDuration.Days} days.");
        if (clean.EndsAt <= utcNow)
            throw new ArgumentException("The event cannot be in the past.");
        return clean;
    }

    // A date without a time zone is read as UTC, like every date of the API.
    public static DateTime ToUtc(DateTime value) => value.Kind == DateTimeKind.Local
        ? value.ToUniversalTime()
        : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
