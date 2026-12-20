using System.Collections.Concurrent;

namespace TelegramGeminiBot.Services;

public enum RateLimitDecision
{
    /// <summary>The prompt may go ahead.</summary>
    Allowed,

    /// <summary>Over the limit, and the user has not been told yet in this window: tell them once.</summary>
    Limited,

    /// <summary>Over the limit and already told: stay silent so the warning itself does not flood the chat.</summary>
    AlreadyNotified
}

/// <summary>
/// Fixed-window, in-memory limiter keyed by Telegram user ID.
/// </summary>
public sealed class UserRateLimiter
{
    private readonly int _permitLimit;
    private readonly TimeSpan _window;
    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<long, Window> _windows = new();

    public UserRateLimiter(int permitLimit, TimeSpan window, TimeProvider timeProvider)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(permitLimit);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(window, TimeSpan.Zero);
        _permitLimit = permitLimit;
        _window = window;
        _timeProvider = timeProvider;
    }

    public RateLimitDecision TryAcquire(long userId)
    {
        if (_permitLimit == 0)
        {
            return RateLimitDecision.Allowed;
        }

        var now = _timeProvider.GetUtcNow();
        var window = _windows.GetOrAdd(userId, _ => new Window(now));

        lock (window)
        {
            if (now - window.Start >= _window)
            {
                window.Start = now;
                window.Count = 0;
                window.Notified = false;
            }

            if (window.Count >= _permitLimit)
            {
                if (window.Notified)
                {
                    return RateLimitDecision.AlreadyNotified;
                }

                window.Notified = true;
                return RateLimitDecision.Limited;
            }

            window.Count++;
        }

        if (_windows.Count > 10_000)
        {
            PruneExpired(now);
        }

        return RateLimitDecision.Allowed;
    }

    private void PruneExpired(DateTimeOffset now)
    {
        foreach (var (key, window) in _windows)
        {
            if (now - window.Start >= _window)
            {
                _windows.TryRemove(key, out _);
            }
        }
    }

    private sealed class Window(DateTimeOffset start)
    {
        public DateTimeOffset Start { get; set; } = start;
        public int Count { get; set; }
        public bool Notified { get; set; }
    }
}
