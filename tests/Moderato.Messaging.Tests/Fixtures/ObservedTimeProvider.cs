using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

namespace Moderato.Messaging.Tests.Fixtures;

/// <summary>
/// A <see cref="FakeTimeProvider"/> that reports every timer created: lets a test wait until the relay waits, without
/// sleeping.
/// </summary>
public sealed class ObservedTimeProvider(
    FakeTimeProvider fake
) : TimeProvider
{
    private readonly ConcurrentQueue<TaskCompletionSource<TimeSpan>> _waiters = new();

    public FakeTimeProvider Fake { get; } = fake;

    public override TimeZoneInfo LocalTimeZone => Fake.LocalTimeZone;

    public override long TimestampFrequency => Fake.TimestampFrequency;

    public override DateTimeOffset GetUtcNow() => Fake.GetUtcNow();

    public override long GetTimestamp() => Fake.GetTimestamp();

    /// <summary>Completes with the due time of the next timer created.</summary>
    public Task<TimeSpan> NextTimer()
    {
        var waiter = new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously);
        _waiters.Enqueue(waiter);
        return waiter.Task;
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = Fake.CreateTimer(callback, state, dueTime, period);
        while (_waiters.TryDequeue(out var waiter))
        {
            waiter.TrySetResult(dueTime);
        }

        return timer;
    }
}
