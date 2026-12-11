using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

/// <summary>The amount is not valid (400 on the field).</summary>
/// <param name="Reason">What is wrong.</param>
public sealed record InvalidAmountError(AmountProblem Reason) : DomainError("accounts.amount-invalid");
