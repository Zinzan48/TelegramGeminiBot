using TelegramGeminiBot.Services;

namespace TelegramGeminiBot.Tests;

public class PollingBackoffTests
{
    [Fact]
    public void Doubles_FromTwoSeconds_UpToSixty()
    {
        var backoff = new PollingBackoff();

        var delays = Enumerable.Range(0, 8).Select(_ => backoff.NextDelay().TotalSeconds).ToArray();

        Assert.Equal([2, 4, 8, 16, 32, 60, 60, 60], delays);
    }

    [Fact]
    public void Reset_StartsOverAtTwoSeconds()
    {
        var backoff = new PollingBackoff();
        backoff.NextDelay();
        backoff.NextDelay();

        backoff.Reset();

        Assert.Equal(TimeSpan.FromSeconds(2), backoff.NextDelay());
    }
}
