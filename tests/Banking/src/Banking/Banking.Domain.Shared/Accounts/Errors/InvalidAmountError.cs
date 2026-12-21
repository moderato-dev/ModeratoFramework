using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>The amount is not valid.</summary>
/// <param name="Reason">What is wrong.</param>
public sealed record InvalidAmountError(AmountProblem Reason) : InvalidError("accounts.amount-invalid");
