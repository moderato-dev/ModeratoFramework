using Moderato.Results;

namespace Banking.Domain.Shared.Accounts.Errors;

/// <summary>The withdrawal limit is not between one cent and <paramref name="Maximum"/>.</summary>
/// <param name="Maximum">The highest limit, <see cref="AccountConstants.MaxWithdrawalLimit"/>.</param>
public sealed record InvalidWithdrawalLimitError(decimal Maximum) : InvalidError("accounts.withdrawal-limit-invalid");
