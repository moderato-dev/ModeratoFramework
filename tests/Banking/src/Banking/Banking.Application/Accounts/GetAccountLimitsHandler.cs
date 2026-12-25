using Banking.Application.Contracts.Accounts;
using Moderato.Settings.Abstractions;

namespace Banking.Application.Accounts;

public sealed class GetAccountLimitsHandler(
    ISettingInspector settings
)
{
    public Task<AccountLimitsResponse> HandleAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(settings.Inspect((AccountLimitSettings s) => s.MaxAccountsPerCustomer).ToResponse());
    }
}
