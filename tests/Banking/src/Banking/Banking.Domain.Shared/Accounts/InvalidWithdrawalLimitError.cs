using Moderato.Results;

namespace Banking.Domain.Shared.Accounts;

/// <summary>The withdrawal limit is not between one cent and <paramref name="Maximum"/> (422).</summary>
/// <param name="Maximum">The highest limit, <see cref="AccountConstants.MaxWithdrawalLimit"/>.</param>
public sealed record InvalidWithdrawalLimitError(decimal Maximum) : DomainError("accounts.withdrawal-limit-invalid");
