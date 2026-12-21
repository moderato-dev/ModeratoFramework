using Moderato.Contracts;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.Tests.Fixtures;

/// <summary>Integration event published by sales, with the end of the order's hold.</summary>
public sealed record OrderPlacedIntegrationEvent(
    OrderId OrderId,
    DateTimeOffset ExpiresAt) : IIntegrationEvent<OrderPlacedIntegrationEvent>
{
    public static string MessageType => "sales.order-placed.v1";
}

/// <summary>Arguments of <see cref="ExpireOrderJob"/>.</summary>
public sealed record ExpireOrderArgs(OrderId OrderId);

/// <summary>A timeout job of orders.</summary>
public sealed class ExpireOrderJob : IJob<ExpireOrderArgs>
{
    public static string Name => "orders.expire-order";

    public Task<JobOutcome> ExecuteAsync(
        ExpireOrderArgs args,
        JobContext context,
        CancellationToken cancellationToken) =>
        Task.FromResult(JobOutcome.Succeeded);
}

/// <summary>A job of another module.</summary>
public sealed class ArchiveOrderJob : IJob<ExpireOrderArgs>
{
    public static string Name => "archive.archive-order";

    public Task<JobOutcome> ExecuteAsync(
        ExpireOrderArgs args,
        JobContext context,
        CancellationToken cancellationToken) =>
        Task.FromResult(JobOutcome.Succeeded);
}

/// <summary>One <see cref="IJobScheduler.ScheduleAsync{TArgs}"/> call.</summary>
public sealed record ScheduledCall(object Args, DateTimeOffset RunAt, string? DeduplicationKey);

/// <summary>Records what is scheduled.</summary>
public sealed class RecordingJobScheduler : IJobScheduler
{
    private readonly List<ScheduledCall> _calls = [];

    public IReadOnlyList<ScheduledCall> Calls => _calls;

    public Task<string> EnqueueAsync<TArgs>(TArgs args, JobOptions options, CancellationToken cancellationToken)
        where TArgs : notnull => throw new NotSupportedException();

    public Task<string> ScheduleAsync<TArgs>(
        TArgs args,
        DateTimeOffset runAt,
        JobOptions options,
        CancellationToken cancellationToken)
        where TArgs : notnull
    {
        ArgumentNullException.ThrowIfNull(options);
        _calls.Add(new ScheduledCall(args, runAt, options.DeduplicationKey));
        return Task.FromResult($"job-{_calls.Count}");
    }

    public Task<bool> CancelAsync(string jobId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}

/// <summary>Lists the registered job names, as <c>AddJobs</c> does.</summary>
public sealed class FixedJobRegistry(
    params string[] names
) : IJobRegistry
{
    public IReadOnlyList<string> JobNames { get; } = names;
}

/// <summary>A handler of the order placed event.</summary>
public sealed class NotifyOrderPlaced : IIntegrationEventHandler<OrderPlacedIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        OrderPlacedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken) =>
        Task.FromResult(MessageOutcome.Handled);
}
