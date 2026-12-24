using System.Collections.Concurrent;
using System.Diagnostics;

namespace Moderato.Messaging.AzureServiceBus.Tests.Fixtures;

public sealed record PumpCall(
    string Subscription,
    MessageEnvelope Envelope,
    int DeliveryCount,
    Activity? Ambient
);

/// <summary>Returns a scripted result (or throws) and records each call with the activity that was current.</summary>
public sealed class ScriptedPump(
    Func<DeliveryResult> step
) : IMessagePump
{
    public ConcurrentQueue<PumpCall> Calls { get; } = new();

    public Task<DeliveryResult> DeliverAsync(
        string subscription,
        MessageEnvelope envelope,
        int deliveryCount,
        CancellationToken cancellationToken)
    {
        Calls.Enqueue(new PumpCall(subscription, envelope, deliveryCount, Activity.Current));
        return Task.FromResult(step());
    }
}

/// <summary>Records what the consumer did with the message, in order.</summary>
internal sealed class RecordingSettlement : IMessageSettlement
{
    public ConcurrentQueue<string> Actions { get; } = new();

    public Task CompleteAsync(CancellationToken cancellationToken)
    {
        Actions.Enqueue("complete");
        return Task.CompletedTask;
    }

    public Task DeadLetterAsync(string reason, string description, CancellationToken cancellationToken)
    {
        Actions.Enqueue($"dead-letter {reason}: {description}");
        return Task.CompletedTask;
    }

    public Task AbandonAsync(CancellationToken cancellationToken)
    {
        Actions.Enqueue("abandon");
        return Task.CompletedTask;
    }

    public void ReleaseSession() => Actions.Enqueue("release");
}
