namespace TelegramGeminiBot.Services;

/// <summary>
/// Exponential delay between failed <c>getUpdates</c> calls: 2s, 4s, 8s … capped at 60s,
/// back to 2s after the next successful poll.
/// </summary>
public sealed class PollingBackoff
{
    public static readonly TimeSpan Initial = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan Maximum = TimeSpan.FromSeconds(60);

    private TimeSpan _next = Initial;

    public TimeSpan NextDelay()
    {
        var delay = _next;
        var doubled = _next * 2;
        _next = doubled > Maximum ? Maximum : doubled;
        return delay;
    }

    public void Reset() => _next = Initial;
}
