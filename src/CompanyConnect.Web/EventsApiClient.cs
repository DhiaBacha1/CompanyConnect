using System.Net;

namespace CompanyConnect.Web;

public record EventDto(
    Guid Id, string Title, string Description, string Location, DateTime StartsAt, DateTime EndsAt,
    Guid OrganizerId, string OrganizerName, Guid? GroupId, string? GroupName,
    int GoingCount, int MaybeCount, string? MyResponse)
{
    // The API speaks UTC; the site shows the time zone of the server, like every other date.
    public DateTime LocalStart => StartsAt.ToLocalTime();
    public DateTime LocalEnd => EndsAt.ToLocalTime();

    public string When => LocalStart.Date == LocalEnd.Date
        ? $"{LocalStart:dddd d MMMM yyyy}, {LocalStart:HH:mm} – {LocalEnd:HH:mm}"
        : $"{LocalStart:ddd d MMM yyyy, HH:mm} – {LocalEnd:ddd d MMM yyyy, HH:mm}";
}

public record EventAttendeeDto(Guid UserId, string DisplayName, string Response);
public record EventDetailsDto(EventDto Event, List<EventAttendeeDto> Attendees);
public record SaveEventRequest(
    string Title, string Description, string Location, DateTime StartsAt, DateTime EndsAt, Guid? GroupId);

public class EventsApiClient(HttpClient http)
{
    public async Task<List<EventDto>> GetEventsAsync(DateTime localFrom, DateTime localTo)
        => await http.GetFromJsonOrDefaultAsync<List<EventDto>>(
            $"api/events?from={Utc(localFrom)}&to={Utc(localTo)}") ?? [];

    // Null when the event does not exist or is not visible.
    public async Task<EventDetailsDto?> GetEventAsync(Guid id)
    {
        try
        {
            return await http.GetFromJsonOrDefaultAsync<EventDetailsDto>($"api/events/{id}");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    // Creates the event, or updates it when an id is given.
    public async Task<(EventDto? Event, string? Error)> SaveAsync(Guid? id, SaveEventRequest request)
    {
        var response = id is null
            ? await http.PostAsJsonAsync("api/events", request)
            : await http.PutAsJsonAsync($"api/events/{id}", request);
        var error = await ReadErrorAsync(response, "Could not save the event.");
        return error is null
            ? (await response.Content.ReadFromJsonOrDefaultAsync<EventDto>(), null)
            : (null, error);
    }

    // The methods below return null on success, or an error message.

    public async Task<string?> DeleteAsync(Guid id)
        => await ReadErrorAsync(await http.DeleteAsync($"api/events/{id}"), "Could not cancel the event.");

    public async Task<string?> RespondAsync(Guid id, string answer)
        => await ReadErrorAsync(
            await http.PutAsJsonAsync($"api/events/{id}/response", new { response = answer }),
            "Could not save your answer.");

    private static string Utc(DateTime local) => Uri.EscapeDataString(local.ToUniversalTime().ToString("O"));

    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response, string fallback)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return "Your session has expired. Please sign in again.";
        if (response.IsSuccessStatusCode) return null;

        var body = await response.Content.ReadFromJsonOrDefaultAsync<PostsApiClient.ErrorBody>();
        return body?.Error ?? fallback;
    }
}
