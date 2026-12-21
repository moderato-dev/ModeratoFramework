using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Jobs.Abstractions;

namespace Banking.Application.Accounts.Jobs;

// <snippet:pay-welcome-bonus-job>
/// <summary>
/// Pays the bonus into the customer's first account, a week after it opened. Runs at least once, so idempotent through
/// <see cref="Account.IsWelcomeBonusPaid"/>; a concurrency conflict returns a retry, a missing account a rejection.
/// </summary>
public sealed class PayWelcomeBonusJob(
    IAccountRepository accounts
) : IJob<PayWelcomeBonusArgs>
{
    /// <summary>
    /// The job name: <c>&lt;module&gt;.&lt;kebab-name&gt;</c>, stored with every pending job: never rename.
    /// </summary>
    public static string Name => "banking.pay-welcome-bonus";

    /// <inheritdoc />
    public async Task<JobOutcome> ExecuteAsync(
        PayWelcomeBonusArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        var account = await accounts.GetAsync(args.AccountId, cancellationToken);
        if (account is null)
            return JobOutcome.From(new AccountErrors.NotFound(args.AccountId));   // NotFoundError: dead at once

        if (account.IsWelcomeBonusPaid || account.IsClosed)
            return JobOutcome.Succeeded;   // idempotent: runs at least once

        account.PayWelcomeBonus();
        var saved = await accounts.SaveAsync(account, cancellationToken);

        return saved.Match(
            success: () => JobOutcome.Succeeded,
            failure: JobOutcome.From   // ConcurrencyError: retried after the backoff
        );
    }
}
// </snippet:pay-welcome-bonus-job>
