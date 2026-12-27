using Banking.Application.Contracts.Accounts.Requests;
using Banking.Domain.Accounts;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Accounts.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Banking.Application.Accounts;

public sealed record GetAccountPatchQuery(
    AccountId AccountId
) : IQuery<Result<(AccountPatch Model, long Version), AccountErrors.NotFound>>;

public sealed class GetAccountPatchHandler(
    IAccountRepository accounts
) : IQueryHandler<GetAccountPatchQuery, Result<(AccountPatch Model, long Version), AccountErrors.NotFound>>
{
    public async Task<Result<(AccountPatch Model, long Version), AccountErrors.NotFound>> HandleAsync(
        GetAccountPatchQuery query,
        CancellationToken cancellationToken) =>
        await accounts.GetAsync(query.AccountId, cancellationToken) is { } account
            ? (
                new AccountPatch { Name = account.Name.Value, WithdrawalLimit = account.WithdrawalLimit.Value },
                account.Version)
            : new AccountErrors.NotFound(query.AccountId);
}
