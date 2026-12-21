using Banking.Application.Contracts.Accounts;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Microsoft.AspNetCore.Authorization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Results;

namespace Banking.Application.Accounts;

// <snippet:get-account-handler>
// The handler authorizes the loaded account: the same answer over HTTP, in a message and in a job.
/// <summary>Reads an account the current user may see (object-level authorization: others are not found).</summary>
/// <param name="accounts">The accounts.</param>
/// <param name="user">The current user.</param>
/// <param name="authorization">Decides with <see cref="AccountAuthorizationHandler"/>.</param>
public sealed class GetAccountHandler(
    IAccountRepository accounts,
    ICurrentUser user,
    IAuthorizationService authorization
)
{
    /// <summary>Reads the account.</summary>
    /// <param name="accountId">The ID.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The account, or <see cref="AccountErrors.NotFound"/> (none, another tenant's, or not the
    /// user's).</returns>
    public async Task<Result<AccountResponse, AccountErrors.NotFound>> HandleAsync(
        AccountId accountId,
        CancellationToken cancellationToken)
    {
        var account = await accounts.GetAsync(accountId, cancellationToken);
        if (account is null || !await authorization.CanAsync(user.Principal, account, AccountOperations.Read))
            return new AccountErrors.NotFound(accountId);

        return account.ToResponse();
    }
}
// </snippet:get-account-handler>
