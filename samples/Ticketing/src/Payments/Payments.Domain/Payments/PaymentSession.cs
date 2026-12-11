namespace Payments.Domain.Payments;

/// <summary>A session at the PSP: the buyer pays on <paramref name="RedirectUrl"/>.</summary>
/// <param name="Reference">The PSP's reference of the session.</param>
/// <param name="RedirectUrl">The PSP's payment page.</param>
public sealed record PaymentSession(string Reference, Uri RedirectUrl);
