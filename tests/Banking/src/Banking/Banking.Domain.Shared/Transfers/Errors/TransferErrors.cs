using Moderato.Results;

namespace Banking.Domain.Shared.Transfers.Errors;

public static partial class TransferErrors
{
    public sealed record NotFound(TransferId TransferId) : NotFoundError("transfers.not-found");
    public sealed record SameAccount() : InvalidError("transfers.same-account");
}
