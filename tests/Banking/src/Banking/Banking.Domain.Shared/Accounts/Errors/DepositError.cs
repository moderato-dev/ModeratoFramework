using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>Why a deposit fails.</summary>
public union DepositError(
    AccountErrors.InvalidAmount,
    AccountErrors.NotFound,
    AccountErrors.Closed,
    ConcurrencyConflictError);
