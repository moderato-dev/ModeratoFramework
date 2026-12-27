using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Microsoft.AspNetCore.Authorization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Accounts;

// <snippet:get-account-handler>
// The handler authorizes the loaded account: a user by the rule, a message or job as a system actor of the tenant.
public sealed record GetAccountQuery(AccountId AccountId) : IQuery<Result<AccountResponse, AccountErrors.NotFound>>;

public sealed class GetAccountHandler(
    IAccountRepository accounts,
    ICurrentUser user,
    IAuthorizationService authorization
) : IQueryHandler<GetAccountQuery, Result<AccountResponse, AccountErrors.NotFound>>
{
    public async Task<Result<AccountResponse, AccountErrors.NotFound>> HandleAsync(
        GetAccountQuery query,
        CancellationToken cancellationToken)
    {
        var account = await accounts.GetAsync(query.AccountId, cancellationToken);
        if (account is null || !await authorization.CanAsync(user.Principal, account, AccountOperations.Read))
            return new AccountErrors.NotFound(query.AccountId);

        return account.ToResponse();
    }
}
// </snippet:get-account-handler>
