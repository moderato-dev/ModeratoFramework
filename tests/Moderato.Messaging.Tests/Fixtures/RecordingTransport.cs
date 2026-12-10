using System.Collections.Concurrent;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.Tests.Fixtures;

/// <summary>Records sent batches; can fail whole batches, single messages, or block until released.</summary>
public sealed class RecordingTransport : IMessageTransport
{
    private readonly ConcurrentQueue<IReadOnlyList<MessageEnvelope>> _batches = new();
    private readonly ConcurrentQueue<Func<IReadOnlyList<MessageEnvelope>, IReadOnlyList<SendFailure>>> _steps = new();

    public IReadOnlyList<IReadOnlyList<MessageEnvelope>> Batches => [.. _batches];

    public IReadOnlyList<MessageEnvelope> Sent => [.. _batches.SelectMany(batch => batch)];

    /// <summary>When set, a send waits for this task: lets a test hold a batch in flight.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <summary>Completes when a send has started (and is waiting at the gate).</summary>
    public TaskCompletionSource SendStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public RecordingTransport ThenThrow(string message = "Broker unreachable.")
    {
        _steps.Enqueue(_ => throw new InvalidOperationException(message));
        return this;
    }

    public RecordingTransport ThenFail(Func<IReadOnlyList<MessageEnvelope>, IReadOnlyList<SendFailure>> failures)
    {
        _steps.Enqueue(failures);
        return this;
    }

    public async Task<IReadOnlyList<SendFailure>> SendAsync(IReadOnlyList<MessageEnvelope> batch, CancellationToken cancellationToken)
    {
        SendStarted.TrySetResult();
        if (Gate is { } gate)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        _batches.Enqueue([.. batch]);
        return _steps.TryDequeue(out var step) ? step(batch) : [];
    }
}
