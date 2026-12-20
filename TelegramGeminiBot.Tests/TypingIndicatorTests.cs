using Microsoft.Extensions.Logging.Abstractions;
using TelegramGeminiBot.Services;

namespace TelegramGeminiBot.Tests;

public class TypingIndicatorTests
{
    [Fact]
    public async Task SendsRepeatedly_UntilDisposed()
    {
        var calls = 0;
        var indicator = TypingIndicator.Start(_ => { Interlocked.Increment(ref calls); return Task.CompletedTask; },
            TimeSpan.FromMilliseconds(20), NullLogger.Instance, CancellationToken.None);

        await WaitUntilAsync(() => Volatile.Read(ref calls) >= 3);
        await indicator.DisposeAsync();
        var afterDispose = Volatile.Read(ref calls);
        await Task.Delay(100);

        Assert.Equal(afterDispose, Volatile.Read(ref calls));
    }

    [Fact]
    public async Task SendFailures_DoNotStopTheLoop()
    {
        var calls = 0;
        var indicator = TypingIndicator.Start(_ =>
            {
                Interlocked.Increment(ref calls);
                throw new InvalidOperationException("Telegram is down");
            },
            TimeSpan.FromMilliseconds(20), NullLogger.Instance, CancellationToken.None);

        await WaitUntilAsync(() => Volatile.Read(ref calls) >= 2);
        await indicator.DisposeAsync();
    }

    [Fact]
    public async Task DisposeTwice_IsSafe()
    {
        var indicator = TypingIndicator.Start(_ => Task.CompletedTask, TimeSpan.FromSeconds(10), NullLogger.Instance, CancellationToken.None);

        await indicator.DisposeAsync();
        await indicator.DisposeAsync();
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Condition not met within 5 seconds.");
            await Task.Delay(10);
        }
    }
}
