using Microsoft.Extensions.Time.Testing;

namespace Moderato.Http.Tests;

/// <summary>
/// Fake time that knows whether a backoff waits on it. Timeouts are timers of a <see cref="CancellationTokenSource"/>;
/// every other timer is a wait of the pipeline itself.
/// </summary>
internal sealed class BackoffTrackingTimeProvider(
    DateTimeOffset start
) : FakeTimeProvider(start)
{
    private int _backoffs;

    public bool HasPendingBackoff => Volatile.Read(ref _backoffs) > 0;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (state is CancellationTokenSource)
            return base.CreateTimer(callback, state, dueTime, period);

        Interlocked.Increment(ref _backoffs);
        var pending = 1;
        void Settle()
        {
            if (Interlocked.Exchange(ref pending, 0) == 1)
                Interlocked.Decrement(ref _backoffs);
        }

        // Settled before the callback: from then on the pipeline works, it does not wait.
        var timer = base.CreateTimer(
            value =>
            {
                Settle();
                callback(value);
            },
            state,
            dueTime,
            period);
        return new Backoff(timer, Settle);
    }

    private sealed class Backoff(
        ITimer timer,
        Action settle
    ) : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => timer.Change(dueTime, period);

        public void Dispose()
        {
            settle();
            timer.Dispose();
        }

        public ValueTask DisposeAsync()
        {
            settle();
            return timer.DisposeAsync();
        }
    }
}
