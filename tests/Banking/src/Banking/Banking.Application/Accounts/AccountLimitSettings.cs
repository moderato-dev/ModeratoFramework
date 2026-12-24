using Banking.Domain.Shared.Accounts;

namespace Banking.Application.Accounts;

// <snippet:setting-definition>
public sealed class AccountLimitSettings
{
    public const string Section = "Banking:AccountLimits";
    public const int HighestMaxAccountsPerCustomer = 100;

    // the initial value is the default in code
    public int MaxAccountsPerCustomer { get; set; } = AccountConstants.MaxAccountsPerCustomer;
}
// </snippet:setting-definition>
