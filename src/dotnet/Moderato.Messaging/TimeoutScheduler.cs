using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>What <c>ScheduleTimeout</c> registered: the job name and the closures over the event.</summary>
internal sealed record TimeoutDefinition<TEvent, TArgs>(
    string JobName, Func<TEvent, TArgs> Args, Func<TEvent, DateTimeOffset> DueAt, Func<TEvent, object> Correlation)
    where TArgs : notnull
{
    public string DeduplicationKey(TEvent integrationEvent) =>
        string.Create(CultureInfo.InvariantCulture, $"{JobName}:{Correlation(integrationEvent)}");
}

/// <summary>The shared subscriber of every timeout (ADR-0041): schedules the job, deduplicated per job name and correlation.</summary>
internal sealed class TimeoutScheduler<TEvent, TArgs>(IJobScheduler jobs, TimeoutDefinition<TEvent, TArgs> timeout) : IIntegrationEventHandler<TEvent>
    where TEvent : class, IIntegrationEvent
    where TArgs : notnull
{
    public async Task<MessageOutcome> HandleAsync(TEvent integrationEvent, MessageContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await jobs.ScheduleAsync(timeout.Args(integrationEvent), timeout.DueAt(integrationEvent),
            JobOptions.Deduplicate(timeout.DeduplicationKey(integrationEvent)), cancellationToken).ConfigureAwait(false);
        return MessageOutcome.Handled;
    }
}

/// <summary>A timeout subscription: the shared subscriber with the module's closures, the scheduler from the delivery's scope.</summary>
internal sealed class TimeoutSubscriptionEntry<TEvent, TArgs>(MessageSubscription descriptor, TimeoutDefinition<TEvent, TArgs> timeout)
    : SubscriptionEntry(descriptor)
    where TEvent : class, IIntegrationEvent
    where TArgs : notnull
{
    public override object? Deserialize(ReadOnlyMemory<byte> body, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize<TEvent>(body.Span, options);

    public override Task<MessageOutcome> InvokeAsync(IServiceProvider scope, object message, MessageContext context, CancellationToken cancellationToken) =>
        new TimeoutScheduler<TEvent, TArgs>(scope.GetRequiredService<IJobScheduler>(), timeout).HandleAsync((TEvent)message, context, cancellationToken);
}
