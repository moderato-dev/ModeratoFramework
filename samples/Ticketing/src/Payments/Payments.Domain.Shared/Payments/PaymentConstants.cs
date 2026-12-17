namespace Payments.Domain.Shared.Payments;

/// <summary>The payment's limits, shared by the domain, the contracts and the database.</summary>
public static class PaymentConstants
{
    /// <summary>ISO 4217 codes have three letters.</summary>
    public const int CurrencyLength = 3;

    /// <summary>Longest user ID of the order's customer.</summary>
    public const int CustomerIdMaxLength = 128;

    /// <summary>Longest reference the PSP gives a session, a refund or a notification.</summary>
    public const int ProviderReferenceMaxLength = 100;

    /// <summary>Longest URL of the PSP's payment page.</summary>
    public const int RedirectUrlMaxLength = 500;

    /// <summary>Longest failure or refund reason.</summary>
    public const int ReasonMaxLength = 200;
}
