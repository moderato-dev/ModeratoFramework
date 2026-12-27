using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Auditing.Abstractions;
using Moderato.Jobs.Abstractions;

namespace Banking.Application.Accounts.Jobs;

// <snippet:pay-welcome-bonus-job>
public sealed class PayWelcomeBonusJob(
    IAccountRepository accounts,
    IAuditScopeFactory audits
) : IJob<PayWelcomeBonusArgs>
{
    public static string Name => "banking.pay-welcome-bonus";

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
        using var audit = audits.Begin("audit.accounts.welcome-bonus-paid");

        var saved = await accounts.SaveAsync(account, cancellationToken);

        return saved.Match(
            success: () => JobOutcome.Succeeded,
            failure: JobOutcome.From   // ConcurrencyError: retried after the backoff
        );
    }
}
// </snippet:pay-welcome-bonus-job>
