using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

/// <summary>Why a deposit fails.</summary>
public union DepositError(InvalidAmountError, AccountNotFoundError, AccountClosedError, ConcurrencyConflictError);
