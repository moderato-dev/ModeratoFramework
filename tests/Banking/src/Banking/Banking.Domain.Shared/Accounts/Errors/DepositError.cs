using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

public union DepositError(
    AccountErrors.InvalidAmount,
    AccountErrors.NotFound,
    AccountErrors.Closed,
    ConcurrencyConflictError);
