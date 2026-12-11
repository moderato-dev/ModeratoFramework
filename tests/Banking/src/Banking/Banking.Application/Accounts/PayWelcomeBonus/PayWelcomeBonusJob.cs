using Banking.Domain.Accounts;
using Moderato.Jobs.Abstractions;

namespace Banking.Application.Accounts.PayWelcomeBonus;

/// <summary>
/// <c>banking.pay-welcome-bonus</c>: pays the bonus into the customer's first account, a week after it opened. Runs at least
/// once, so idempotent through <see cref="Account.IsWelcomeBonusPaid"/>; a conflict throws and the job is retried.
/// </summary>
public sealed class PayWelcomeBonusJob(IAccountRepository accounts) : IJob<PayWelcomeBonusArgs>
{
    /// <summary>The job name.</summary>
    public const string Name = "banking.pay-welcome-bonus";

    /// <inheritdoc />
    public async Task ExecuteAsync(PayWelcomeBonusArgs args, JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        var account = await accounts.GetAsync(args.AccountId, cancellationToken)
            ?? throw new PermanentJobFailureException($"Account {args.AccountId} no longer exists.");
        if (account.IsWelcomeBonusPaid || account.IsClosed) return;

        account.PayWelcomeBonus();
        var saved = await accounts.SaveAsync(account, cancellationToken);
        if (saved.IsFailure) throw new InvalidOperationException($"Account {args.AccountId} changed while paying the welcome bonus; retrying.");
    }
}
