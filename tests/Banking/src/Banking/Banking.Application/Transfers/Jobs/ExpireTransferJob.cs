using Banking.Domain.Shared.Transfers.Errors;
using Banking.Domain.Transfers;
using Moderato.Jobs.Abstractions;

namespace Banking.Application.Transfers.Jobs;

public sealed class ExpireTransferJob(
    ITransferRepository transfers
) : IJob<ExpireTransferArgs>
{
    public static string Name => "banking.expire-transfer";

    public async Task<JobOutcome> ExecuteAsync(
        ExpireTransferArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        var transfer = await transfers.GetAsync(args.TransferId, cancellationToken);
        if (transfer is null)
            return JobOutcome.From(new TransferErrors.NotFound(args.TransferId));

        if (!transfer.Expire())
            return JobOutcome.Succeeded;

        var saved = await transfers.SaveAsync(transfer, cancellationToken);

        return saved.Match(
            success: () => JobOutcome.Succeeded,
            failure: JobOutcome.From
        );
    }
}
