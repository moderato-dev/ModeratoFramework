namespace Banking.Domain.Shared.Customers;

public static class CustomerConstants
{
    public const string NamePattern = @"^[\p{L}\p{M} .'-]+$";
    public const int OnlineBankingUserIdMaxLength = 128;
}
