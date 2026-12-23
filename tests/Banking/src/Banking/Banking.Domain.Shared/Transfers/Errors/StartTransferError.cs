using Banking.Domain.Shared.Accounts.Errors;

namespace Banking.Domain.Shared.Transfers.Errors;

public union StartTransferError(AccountErrors.InvalidAmount, AccountErrors.NotFound, TransferErrors.SameAccount);
