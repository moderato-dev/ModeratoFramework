namespace Banking.Domain.Shared.Accounts;

public static class AccountConstants
{
    public const int MaxAccountsPerCustomer = 5;
    public const string NamePattern = @"^[\p{L}\p{N} .'-]+$";
    public const double MaxAmount = 1_000_000;
    public const double MinAmount = 0.01;
    public const decimal DefaultWithdrawalLimit = 1_000m;
    public const decimal MaxWithdrawalLimit = 10_000m;
    public const decimal WelcomeBonus = 25m;
    public const int WelcomeBonusDelayInDays = 7;
}
