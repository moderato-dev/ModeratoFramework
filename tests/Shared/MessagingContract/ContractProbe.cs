using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.Contract;

/// <summary>The event every transport contract test sends.</summary>
public sealed record ContractHappened(string Text, int Sequence) : IIntegrationEvent<ContractHappened>
{
    public static string MessageType => MessageTransportContract.HappenedType;
}

/// <summary>A second event type, to prove routing by type.</summary>
public sealed record ContractOtherHappened(string Text) : IIntegrationEvent<ContractOtherHappened>
{
    public static string MessageType => MessageTransportContract.OtherHappenedType;
}

/// <summary>One handler call as the contract sees it.</summary>
public sealed record ProbeCall(
    string Module,
    object Message,
    MessageContext Context,
    string? UserId,
    string? SystemActor,
    string? TriggeredByUserId,
    ActivityTraceId? TraceId
);

/// <summary>
/// Shared by the contract handlers (singleton): scripts their outcomes per module and records every call. Waits are
/// bounded and event-driven (no sleeping): they complete as soon as a matching call arrives.
/// </summary>
public sealed class ContractProbe
{
    private readonly ConcurrentQueue<ProbeCall> _calls = new();
    private readonly ConcurrentDictionary<string, ConcurrentQueue<Func<MessageOutcome>>> _scripts = new(
        StringComparer.Ordinal);
    private readonly Lock _lock = new();
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public IReadOnlyList<ProbeCall> Calls => [.. _calls];

    public IReadOnlyList<ProbeCall> CallsOf(string module) => [.. _calls.Where(call => call.Module == module)];

    /// <summary>
    /// The next call in <paramref name="module"/> runs <paramref name="step"/> (throw for a transient failure).
    /// </summary>
    public ContractProbe Then(string module, Func<MessageOutcome> step)
    {
        _scripts.GetOrAdd(module, _ => new()).Enqueue(step);
        return this;
    }

    public async Task<MessageOutcome> HandleAsync(
        string module,
        object message,
        MessageContext context,
        IServiceProvider scope)
    {
        var user = scope.GetService<ICurrentUser>();
        var call = new ProbeCall(
            module,
            message,
            context,
            user?.UserId,
            user?.SystemActor,
            user?.TriggeredByUserId,
            Activity.Current?.TraceId);
        var step = _scripts.TryGetValue(module, out var steps) && steps.TryDequeue(out var next)
            ? next
            : () => MessageOutcome.Handled;

        // A real handler awaits I/O: yielding lets a transport that ignores partition order interleave, so the order
        // test can catch it.
        await Task.Yield();
        try
        {
            return step();
        }
        finally
        {
            _calls.Enqueue(call);
            Signal();
        }
    }

    /// <summary>
    /// Waits until <paramref name="isDone"/> holds for the recorded calls, at most <paramref name="timeout"/>.
    /// </summary>
    public async Task WaitUntilAsync(
        Func<IReadOnlyList<ProbeCall>, bool> isDone,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        while (true)
        {
            Task changed;
            lock (_lock)
            {
                changed = _changed.Task;
            }

            if (isDone(Calls))
            {
                return;
            }

            try
            {
                await changed.WaitAsync(deadline.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException(
                    $"The expected deliveries did not arrive within {timeout}. Calls: {string.Join("; ", Calls)}");
            }
        }
    }

    private void Signal()
    {
        lock (_lock)
        {
            _changed.TrySetResult();
            _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }
}

/// <summary>Consumer in module <c>alpha</c>.</summary>
public sealed class AlphaHandler(
    ContractProbe probe,
    IServiceProvider scope
) : IIntegrationEventHandler<ContractHappened>,
    IIntegrationEventHandler<ContractOtherHappened>
{
    public Task<MessageOutcome> HandleAsync(
        ContractHappened integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        probe.HandleAsync(MessageTransportContract.Alpha, integrationEvent, context, scope);

    public Task<MessageOutcome> HandleAsync(
        ContractOtherHappened integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        probe.HandleAsync(MessageTransportContract.Alpha, integrationEvent, context, scope);
}

/// <summary>Consumer in module <c>beta</c>.</summary>
public sealed class BetaHandler(
    ContractProbe probe,
    IServiceProvider scope
) : IIntegrationEventHandler<ContractHappened>,
    IIntegrationEventHandler<ContractOtherHappened>
{
    public Task<MessageOutcome> HandleAsync(
        ContractHappened integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        probe.HandleAsync(MessageTransportContract.Beta, integrationEvent, context, scope);

    public Task<MessageOutcome> HandleAsync(
        ContractOtherHappened integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        probe.HandleAsync(MessageTransportContract.Beta, integrationEvent, context, scope);
}
