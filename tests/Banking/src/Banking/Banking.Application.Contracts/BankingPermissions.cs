namespace Banking.Application.Contracts;

/// <summary>
/// The module's permissions: each is an authorization policy of the same name (<c>AddPermissions</c>) and a
/// <c>permission</c>
/// claim value. Flat constants: nested public types trip CA1034.
/// </summary>
public static class BankingPermissions
{
    /// <summary>Register new customers.</summary>
    public const string CustomersRegister = "banking.customers.register";

    /// <summary>Read every customer of the tenant.</summary>
    public const string CustomersRead = "banking.customers.read";

    /// <summary>Block customers.</summary>
    public const string CustomersBlock = "banking.customers.block";

    /// <summary>Open accounts for customers; also the eligible-customer lookup.</summary>
    public const string AccountsOpen = "banking.accounts.open";

    /// <summary>Read every account of the tenant.</summary>
    public const string AccountsRead = "banking.accounts.read";

    /// <summary>Read only the accounts the user holds (online banking); others answer 404.</summary>
    public const string AccountsReadOwn = "banking.accounts.read-own";

    /// <summary>Rename, change and close accounts.</summary>
    public const string AccountsManage = "banking.accounts.manage";

    /// <summary>Deposit and withdraw.</summary>
    public const string AccountsTransact = "banking.accounts.transact";

    /// <summary>Change the banking settings of the own tenant.</summary>
    public const string SettingsManageTenant = "banking.settings.manage-tenant";

    /// <summary>Change the banking settings every tenant starts from.</summary>
    public const string SettingsManagePlatform = "banking.settings.manage-platform";

    /// <summary>Read the safe deposit boxes of the branches the user has it on.</summary>
    public const string BoxesRead = "banking.boxes.read";

    /// <summary>Open a branch in the regions the user has it on.</summary>
    public const string BranchesCreate = "banking.branches.create";

    /// <summary>Rename, archive and restore the branches the user has it on.</summary>
    public const string BranchesManage = "banking.branches.manage";

    /// <summary>Every permission of the module, for <c>AddPermissions</c>.</summary>
    public static IReadOnlyList<string> All { get; } =
        [
            CustomersRegister,
            CustomersRead,
            CustomersBlock,
            AccountsOpen,
            AccountsRead,
            AccountsReadOwn,
            AccountsManage,
            AccountsTransact,
            SettingsManageTenant,
            SettingsManagePlatform,
            BoxesRead,
            BranchesCreate,
            BranchesManage
        ];
}
