using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.Tests.Fixtures;

/// <summary>What a handler saw on one call.</summary>
public sealed record HandlerCall(
    string Handler,
    object Message,
    MessageContext? Context,
    string? UserId,
    string? SystemActor,
    string? TriggeredByUserId,
    Activity? Activity,
    IServiceProvider? Scope
);

/// <summary>
/// Scripts the test handlers (singleton): queued outcomes or exceptions per handler, and a record of every call.
/// </summary>
public sealed class HandlerScript
{
    private readonly ConcurrentDictionary<string, ConcurrentQueue<Func<MessageOutcome>>> _steps = new(
        StringComparer.Ordinal);
    private readonly ConcurrentQueue<HandlerCall> _calls = new();

    public IReadOnlyList<HandlerCall> Calls => [.. _calls];

    public IReadOnlyList<HandlerCall> CallsOf(string handler) => [.. _calls.Where(call => call.Handler == handler)];

    /// <summary>
    /// The next call of <paramref name="handler"/> runs <paramref name="step"/>; without a step it returns Handled.
    /// </summary>
    public HandlerScript Then(string handler, Func<MessageOutcome> step)
    {
        _steps.GetOrAdd(handler, _ => new()).Enqueue(step);
        return this;
    }

    public HandlerScript ThenThrow(string handler, string message = "Database unreachable.") =>
        Then(handler, () => throw new InvalidOperationException(message));

    public void Record(string handler, object message) =>
        _calls.Enqueue(new(handler, message, null, null, null, null, Activity.Current, null));

    public Task<MessageOutcome> RunAsync(string handler, object message, MessageContext context, IServiceProvider scope)
    {
        var user = scope.GetService<ICurrentUser>();
        _calls.Enqueue(new(
            handler,
            message,
            context,
            user?.UserId,
            user?.SystemActor,
            user?.TriggeredByUserId,
            Activity.Current,
            scope));
        return Task.FromResult(_steps.TryGetValue(handler, out var steps) && steps.TryDequeue(out var step)
            ? step()
            : MessageOutcome.Handled);
    }
}
