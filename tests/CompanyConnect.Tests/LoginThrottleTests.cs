using CompanyConnect.Application.Auth;

namespace CompanyConnect.Tests;

public class LoginThrottleTests
{
    private const string Email = "ann@company.com";
    private readonly FakeClock clock = new();

    [Fact]
    public void BlocksOnlyThatEmail_AfterTooManyFailures()
    {
        var throttle = new LoginThrottle(clock);
        Fail(throttle, LoginThrottle.MaxFailures - 1);
        Assert.False(throttle.IsBlocked(Email));

        Fail(throttle, 1);
        Assert.True(throttle.IsBlocked(Email));
        Assert.False(throttle.IsBlocked("bob@company.com"));
    }

    [Fact]
    public void Unblocks_WhenTheWindowHasPassed()
    {
        var throttle = new LoginThrottle(clock);
        Fail(throttle, LoginThrottle.MaxFailures);

        clock.Now += LoginThrottle.Window;

        Assert.False(throttle.IsBlocked(Email));
        Fail(throttle, 1);
        Assert.False(throttle.IsBlocked(Email));
    }

    [Fact]
    public void SuccessfulLogin_ClearsTheFailures()
    {
        var throttle = new LoginThrottle(clock);
        Fail(throttle, LoginThrottle.MaxFailures - 1);
        throttle.Reset(Email);
        Fail(throttle, 1);

        Assert.False(throttle.IsBlocked(Email));
    }

    private static void Fail(LoginThrottle throttle, int times)
    {
        for (var i = 0; i < times; i++)
            throttle.RecordFailure(Email);
    }

    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
