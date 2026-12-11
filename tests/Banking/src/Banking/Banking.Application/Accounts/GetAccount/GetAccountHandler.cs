using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Accounts;
using Moderato.Results;

namespace Banking.Application.Accounts.GetAccount;

/// <summary>Reads an account the viewer may see (object-level authorization: others are not found).</summary>
public sealed class GetAccountHandler(IAccountRepository accounts, ICustomerRepository customers)
{
    /// <summary>Reads the account.</summary>
    /// <param name="accountId">The ID.</param>
    /// <param name="viewer">Who reads it.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The account, or <see cref="AccountNotFoundError"/> (none, another tenant's, or not the viewer's).</returns>
    public async Task<Result<AccountResponse, AccountNotFoundError>> HandleAsync(
        AccountId accountId, AccountViewer viewer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(viewer);
        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null) return new AccountNotFoundError(accountId);
        if (viewer.HolderUserId is { } userId)
        {
            var holder = await customers.GetAsync(account.CustomerId, cancellationToken);
            if (!string.Equals(holder?.OnlineBankingUserId, userId, StringComparison.Ordinal)) return new AccountNotFoundError(accountId);
        }

        return account.ToResponse();
    }
}
