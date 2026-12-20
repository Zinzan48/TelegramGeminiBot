using TelegramGeminiBot.Services;

namespace TelegramGeminiBot.Tests;

public class UserRateLimiterTests
{
    private sealed class ManualTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void BlocksAfterLimit_UntilWindowElapses()
    {
        var clock = new ManualTimeProvider();
        var limiter = new UserRateLimiter(2, TimeSpan.FromMinutes(1), clock);

        Assert.Equal(RateLimitDecision.Allowed, limiter.TryAcquire(1));
        Assert.Equal(RateLimitDecision.Allowed, limiter.TryAcquire(1));
        Assert.NotEqual(RateLimitDecision.Allowed, limiter.TryAcquire(1));

        clock.Now += TimeSpan.FromMinutes(1);

        Assert.Equal(RateLimitDecision.Allowed, limiter.TryAcquire(1));
    }

    [Fact]
    public void OnlyTheFirstBlockedRequestInAWindow_AsksForANotice()
    {
        var clock = new ManualTimeProvider();
        var limiter = new UserRateLimiter(1, TimeSpan.FromMinutes(1), clock);

        Assert.Equal(RateLimitDecision.Allowed, limiter.TryAcquire(1));
        Assert.Equal(RateLimitDecision.Limited, limiter.TryAcquire(1));
        Assert.Equal(RateLimitDecision.AlreadyNotified, limiter.TryAcquire(1));
        Assert.Equal(RateLimitDecision.AlreadyNotified, limiter.TryAcquire(1));

        clock.Now += TimeSpan.FromMinutes(1);

        Assert.Equal(RateLimitDecision.Allowed, limiter.TryAcquire(1));
        Assert.Equal(RateLimitDecision.Limited, limiter.TryAcquire(1));
    }

    [Fact]
    public void LimitsAreTrackedPerUser()
    {
        var limiter = new UserRateLimiter(1, TimeSpan.FromMinutes(1), new ManualTimeProvider());

        Assert.Equal(RateLimitDecision.Allowed, limiter.TryAcquire(1));
        Assert.Equal(RateLimitDecision.Limited, limiter.TryAcquire(1));
        Assert.Equal(RateLimitDecision.Allowed, limiter.TryAcquire(2));
    }

    [Fact]
    public void ZeroLimit_DisablesLimiting()
    {
        var limiter = new UserRateLimiter(0, TimeSpan.FromMinutes(1), new ManualTimeProvider());

        Assert.All(Enumerable.Range(0, 100), _ => Assert.Equal(RateLimitDecision.Allowed, limiter.TryAcquire(1)));
    }
}
