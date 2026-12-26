namespace CompanyConnect.Application.Auth;

// Slows down password guessing: after 5 failed attempts for an email, sign-in with that email is refused
// until 15 minutes have passed since the first of them. Sessions that are already open are not affected.
// Counted per email, not per IP address: every request reaches the API from the Blazor server.
// Kept in memory, so the counters restart with the API and are not shared between several instances.
public sealed class LoginThrottle(TimeProvider clock)
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private const int CleanupThreshold = 10_000;

    private readonly Lock gate = new();
    private readonly Dictionary<string, (int Count, DateTimeOffset Since)> failures = [];

    public bool IsBlocked(string email)
    {
        lock (gate)
            return failures.TryGetValue(email, out var entry)
                && !IsExpired(entry.Since)
                && entry.Count >= MaxFailures;
    }

    public void RecordFailure(string email)
    {
        lock (gate)
        {
            if (failures.Count >= CleanupThreshold)
                foreach (var key in failures.Where(f => IsExpired(f.Value.Since)).Select(f => f.Key).ToList())
                    failures.Remove(key);

            failures[email] = failures.TryGetValue(email, out var entry) && !IsExpired(entry.Since)
                ? (entry.Count + 1, entry.Since)
                : (1, clock.GetUtcNow());
        }
    }

    public void Reset(string email)
    {
        lock (gate)
            failures.Remove(email);
    }

    private bool IsExpired(DateTimeOffset since) => clock.GetUtcNow() - since >= Window;
}
