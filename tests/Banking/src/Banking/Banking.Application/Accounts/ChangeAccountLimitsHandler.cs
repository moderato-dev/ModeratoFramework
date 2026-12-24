using Banking.Application.Contracts.Accounts;
using Moderato.Results;
using Moderato.Settings.Abstractions;

namespace Banking.Application.Accounts;

// <snippet:change-settings-handler>
public sealed class ChangeAccountLimitsHandler(
    ISettingsWriter settings
)
{
    public Task<Result<ChangeSettingsError>> HandleAsync(
        SettingLayer layer,
        ChangeAccountLimitsRequest request,
        CancellationToken cancellationToken) =>
        settings.ChangeAsync<AccountLimitSettings>(
            layer,
            change =>
            {
                if (request.MaxAccountsPerCustomer is { } maximum)
                    change.Set(s => s.MaxAccountsPerCustomer, maximum);
                else
                    change.Reset(s => s.MaxAccountsPerCustomer); // follow the layer below again
            },
            cancellationToken);
}
// </snippet:change-settings-handler>
