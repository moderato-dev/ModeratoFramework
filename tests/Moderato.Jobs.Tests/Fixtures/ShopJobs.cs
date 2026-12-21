using Moderato.Jobs.Abstractions;
using Moderato.Results;
using Moderato.StronglyTypedValues;

namespace Moderato.Jobs.Tests.Fixtures;

[StronglyTypedId]
public readonly partial record struct OrderId(long Value);

public sealed record SendReceiptArgs(OrderId OrderId);

public sealed record NightlyCleanupArgs(int BatchSize);

public sealed record RecalculatePricesArgs;

/// <summary>Records each run in the <see cref="JobProbe"/> and then does what the probe's script says.</summary>
public sealed class SendReceiptJob(
    JobProbe probe,
    IServiceProvider scope
) : IJob<SendReceiptArgs>
{
    public static string Name => "shop.send-receipt";

    public Task<JobOutcome> ExecuteAsync(
        SendReceiptArgs args,
        JobContext context,
        CancellationToken cancellationToken) =>
        probe.RunAsync(args, context, scope, cancellationToken);
}

public sealed class NightlyCleanupJob(
    JobProbe probe,
    IServiceProvider scope
) : IJob<NightlyCleanupArgs>
{
    public static string Name => "shop.nightly-cleanup";

    public Task<JobOutcome> ExecuteAsync(
        NightlyCleanupArgs args,
        JobContext context,
        CancellationToken cancellationToken) =>
        probe.RunAsync(args, context, scope, cancellationToken);
}

public sealed class RecalculatePricesJob(
    JobProbe probe,
    IServiceProvider scope
) : IJob<RecalculatePricesArgs>
{
    public static string Name => "shop.recalculate-prices";

    public Task<JobOutcome> ExecuteAsync(
        RecalculatePricesArgs args,
        JobContext context,
        CancellationToken cancellationToken) =>
        probe.RunAsync(args, context, scope, cancellationToken);
}

/// <summary>The same arguments as <see cref="SendReceiptJob"/>, in another module.</summary>
public sealed class BillingSendReceiptJob : IJob<SendReceiptArgs>
{
    public static string Name => "billing.send-receipt";

    public Task<JobOutcome> ExecuteAsync(
        SendReceiptArgs args,
        JobContext context,
        CancellationToken cancellationToken) =>
        Task.FromResult(JobOutcome.Succeeded);
}

/// <summary>A copy-paste mistake: the name of <see cref="SendReceiptJob"/>.</summary>
public sealed class SendReceiptCopyJob : IJob<NightlyCleanupArgs>
{
    public static string Name => "shop.send-receipt";

    public Task<JobOutcome> ExecuteAsync(
        NightlyCleanupArgs args,
        JobContext context,
        CancellationToken cancellationToken) =>
        Task.FromResult(JobOutcome.Succeeded);
}

/// <summary>A name that is not kebab-case.</summary>
public sealed class BadlyNamedJob : IJob<RecalculatePricesArgs>
{
    public static string Name => "shop.RecalculatePrices";

    public Task<JobOutcome> ExecuteAsync(
        RecalculatePricesArgs args,
        JobContext context,
        CancellationToken cancellationToken) =>
        Task.FromResult(JobOutcome.Succeeded);
}

/// <summary>Implements <see cref="IJob"/> by hand and never hands its arguments type to the registration.</summary>
public sealed class SilentJob : IJob
{
    public static string Name => "shop.silent";

    public static void Accept<TSelf>(IJobTypeVisitor visitor)
        where TSelf : class, IJob
    {
    }
}

/// <summary>Implements <see cref="IJob"/> by hand and hands another job to the registration.</summary>
public sealed class ImpostorJob : IJob
{
    public static string Name => "shop.impostor";

    public static void Accept<TSelf>(IJobTypeVisitor visitor)
        where TSelf : class, IJob
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit<SendReceiptJob, SendReceiptArgs>();
    }
}

/// <summary>Re-implements <see cref="IJob.Accept{TSelf}"/> and hands itself over twice.</summary>
public sealed class EchoJob : IJob<RecalculatePricesArgs>
{
    public static string Name => "shop.echo";

    static void IJob.Accept<TSelf>(IJobTypeVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(visitor);
        visitor.Visit<EchoJob, RecalculatePricesArgs>();
        visitor.Visit<EchoJob, RecalculatePricesArgs>();
    }

    public Task<JobOutcome> ExecuteAsync(
        RecalculatePricesArgs args,
        JobContext context,
        CancellationToken cancellationToken) =>
        Task.FromResult(JobOutcome.Succeeded);
}

/// <summary>An order changed while the job ran: retried.</summary>
public sealed record OrderChangedError(OrderId OrderId) : ConcurrencyError("shop.order-changed");

/// <summary>The order is gone: dead at once.</summary>
public sealed record OrderGoneError(OrderId OrderId) : NotFoundError("shop.order-gone");
