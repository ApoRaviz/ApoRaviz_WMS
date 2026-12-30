using Wms.Api.Auth;

namespace Wms.Api.Tests;

public sealed class LoginThrottleTests
{
    private const string Ip = "192.0.2.1";
    private const string Username = "worker";

    [Fact]
    public async Task ConcurrentRequestsShareExactlyFiveReservations()
    {
        var throttle = new LoginThrottle(new TestClock());
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = Enumerable.Range(0, 32).Select(async _ =>
        {
            await start.Task;
            return throttle.TryReserve(Ip, Username);
        }).ToArray();

        start.SetResult();
        var results = await Task.WhenAll(requests);
        Assert.Equal(5, results.Count(accepted => accepted));
        Assert.False(throttle.TryReserve(Ip, Username));
    }

    [Fact]
    public void WindowRunsFromLastAcceptedAttemptAndRejectionDoesNotExtendIt()
    {
        var clock = new TestClock();
        var throttle = new LoginThrottle(clock);
        for (var i = 0; i < 4; i++) Assert.True(throttle.TryReserve(Ip, Username));
        clock.Advance(TimeSpan.FromMinutes(14));
        Assert.True(throttle.TryReserve(Ip, Username));

        clock.Advance(TimeSpan.FromMinutes(15) - TimeSpan.FromTicks(1));
        Assert.False(throttle.TryReserve(Ip, Username));
        clock.Advance(TimeSpan.FromTicks(1));
        UseAllAttempts(throttle, Ip, Username);
    }

    [Fact]
    public void SuccessfulLoginClearsOnlyItsOwnIpAndUsername()
    {
        var throttle = new LoginThrottle(new TestClock());
        UseAllAttempts(throttle, Ip, Username);
        UseAllAttempts(throttle, Ip, "another");
        UseAllAttempts(throttle, "192.0.2.2", Username);

        throttle.Clear(Ip, Username);
        UseAllAttempts(throttle, Ip, Username);
        Assert.False(throttle.TryReserve(Ip, "another"));
        Assert.False(throttle.TryReserve("192.0.2.2", Username));
    }

    [Fact]
    public void LongNamesSharingAPrefixHaveSeparateLimits()
    {
        var throttle = new LoginThrottle(new TestClock());
        var prefix = new string('a', 4096);
        UseAllAttempts(throttle, Ip, prefix + "one");
        UseAllAttempts(throttle, Ip, prefix + "two");
    }

    [Fact]
    public void AtCapacityOnlyTheOldestReservationIsEvictedForANewKey()
    {
        var throttle = new LoginThrottle(new TestClock());
        UseAllAttempts(throttle, Ip, "oldest");
        UseAllAttempts(throttle, Ip, "next");
        for (var i = 0; i < 9_998; i++) Assert.True(throttle.TryReserve(Ip, $"user{i}"));
        Assert.False(throttle.TryReserve(Ip, "oldest"));
        Assert.True(throttle.TryReserve(Ip, "new"));
        Assert.False(throttle.TryReserve(Ip, "next"));
        Assert.True(throttle.TryReserve(Ip, "oldest"));
    }

    private static void UseAllAttempts(LoginThrottle throttle, string ip, string username)
    {
        for (var i = 0; i < 5; i++) Assert.True(throttle.TryReserve(ip, username));
        Assert.False(throttle.TryReserve(ip, username));
    }

    private sealed class TestClock : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public void Advance(TimeSpan elapsed) => _ticks += elapsed.Ticks;
    }
}
