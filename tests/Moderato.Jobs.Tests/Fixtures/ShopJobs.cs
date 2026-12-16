using Moderato.Ids;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs.Tests.Fixtures;

[StronglyTypedId]
public readonly partial record struct OrderId(long Value);

public sealed record SendReceiptArgs(OrderId OrderId);

public sealed record NightlyCleanupArgs(int BatchSize);

public sealed record RecalculatePricesArgs;

/// <summary>Records each run in the <see cref="JobProbe"/> and then does what the probe's script says.</summary>
public sealed class SendReceiptJob(JobProbe probe, IServiceProvider scope) : IJob<SendReceiptArgs>
{
    public Task ExecuteAsync(SendReceiptArgs args, JobContext context, CancellationToken cancellationToken) =>
        probe.RunAsync(args, context, scope, cancellationToken);
}

public sealed class NightlyCleanupJob(JobProbe probe, IServiceProvider scope) : IJob<NightlyCleanupArgs>
{
    public Task ExecuteAsync(NightlyCleanupArgs args, JobContext context, CancellationToken cancellationToken) =>
        probe.RunAsync(args, context, scope, cancellationToken);
}

public sealed class RecalculatePricesJob(JobProbe probe, IServiceProvider scope) : IJob<RecalculatePricesArgs>
{
    public Task ExecuteAsync(RecalculatePricesArgs args, JobContext context, CancellationToken cancellationToken) =>
        probe.RunAsync(args, context, scope, cancellationToken);
}
