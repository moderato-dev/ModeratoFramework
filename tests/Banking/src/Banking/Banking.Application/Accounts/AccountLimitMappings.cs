using Banking.Application.Contracts.Accounts.Responses;
using Moderato.Settings.Abstractions;

namespace Banking.Application.Accounts;

// <snippet:setting-origin-mapping>
// what settings.Inspect((AccountLimitSettings s) => s.MaxAccountsPerCustomer) gave
public static class AccountLimitMappings
{
    public static AccountLimitsResponse ToResponse(this SettingState<int> maximum) => new()
    {
        MaxAccountsPerCustomer = maximum.Value,
        MaxAccountsPerCustomerOrigin = maximum.ToOrigin(), // who set it, who locked it
        HighestMaxAccountsPerCustomer =
            (int?)maximum.Limit?.Maximum ?? AccountLimitSettings.HighestMaxAccountsPerCustomer,
    };
}
// </snippet:setting-origin-mapping>
