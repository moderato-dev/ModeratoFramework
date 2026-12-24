using Banking.Domain.Shared.Transfers;

namespace Banking.Application.Transfers.Jobs;

public sealed record ExpireTransferArgs(TransferId TransferId);
