using Banking.Application.Contracts.Accounts.Responses;
using Moderato.Contracts;
using Moderato.Settings.Abstractions;

namespace Banking.Application.Accounts;

public sealed record GetAccountLimitsQuery : IQuery<AccountLimitsResponse>;

public sealed class GetAccountLimitsHandler(
    ISettingInspector settings
) : IQueryHandler<GetAccountLimitsQuery, AccountLimitsResponse>
{
    public Task<AccountLimitsResponse> HandleAsync(
        GetAccountLimitsQuery query,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(settings.Inspect((AccountLimitSettings s) => s.MaxAccountsPerCustomer).ToResponse());
    }
}
