namespace Banking.Domain.Shared.Accounts;

/// <summary>Limits and amounts of an account, shared by the domain, data annotations, the EF Core mapping and the lookups.</summary>
public static class AccountConstants
{
    /// <summary>Most open accounts per customer.</summary>
    public const int MaxAccountsPerCustomer = 5;

    /// <summary>Longest account name.</summary>
    public const int NameMaxLength = 100;

    /// <summary>Letters, digits, spaces, dots, apostrophes and hyphens.</summary>
    public const string NamePattern = @"^[\p{L}\p{N} .'-]+$";

    /// <summary>Largest single deposit or withdrawal, in euro.</summary>
    public const double MaxAmount = 1_000_000;

    /// <summary>Smallest amount: one cent.</summary>
    public const double MinAmount = 0.01;

    /// <summary>Withdrawal limit of a new account, in euro.</summary>
    public const decimal DefaultWithdrawalLimit = 1_000m;

    /// <summary>Highest withdrawal limit a holder can set, in euro.</summary>
    public const decimal MaxWithdrawalLimit = 10_000m;

    /// <summary>Bonus on a customer's first account, in euro.</summary>
    public const decimal WelcomeBonus = 25m;

    /// <summary>Days after the first account opened before the welcome bonus is paid.</summary>
    public const int WelcomeBonusDelayInDays = 7;
}
