namespace TelegramGeminiBot.Services;

/// <summary>
/// Keeps Telegram's "typing…" status visible while the AI works. Telegram shows it for about
/// five seconds per call, so it is re-sent every <c>interval</c> until disposed. Send failures are
/// logged and ignored: the indicator is cosmetic and must never break the reply.
/// </summary>
public sealed class TypingIndicator : IAsyncDisposable
{
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(4);

    private readonly CancellationTokenSource _cts;
    private readonly Task _loop;
    private int _disposed;

    private TypingIndicator(Func<CancellationToken, Task> sendTyping, TimeSpan interval, ILogger logger, CancellationToken cancellationToken)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _loop = RunAsync(sendTyping, interval, logger, _cts.Token);
    }

    public static TypingIndicator Start(Func<CancellationToken, Task> sendTyping, TimeSpan interval, ILogger logger, CancellationToken cancellationToken) =>
        new(sendTyping, interval, logger, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        await _cts.CancelAsync();
        await _loop;
        _cts.Dispose();
    }

    private static async Task RunAsync(Func<CancellationToken, Task> sendTyping, TimeSpan interval, ILogger logger, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await sendTyping(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Failed to send the typing indicator.");
            }

            try
            {
                await Task.Delay(interval, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
