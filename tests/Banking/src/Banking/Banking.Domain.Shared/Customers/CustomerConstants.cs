namespace Banking.Domain.Shared.Customers;

/// <summary>Limits of a customer, shared by the domain, data annotations, the EF Core mapping and the migrations.</summary>
public static class CustomerConstants
{
    /// <summary>Longest name.</summary>
    public const int NameMaxLength = 200;

    /// <summary>Letters (any script), combining marks, spaces, apostrophes, dots and hyphens.</summary>
    public const string NamePattern = @"^[\p{L}\p{M} .'-]+$";

    /// <summary>Longest online banking user ID (the IdP's subject).</summary>
    public const int OnlineBankingUserIdMaxLength = 128;
}
