namespace Payments.Domain.Payments;

/// <summary>
/// The payment service provider (PSP), in Payments' terms: opens a payment session the buyer pays in, cancels it,
/// refunds, and reads the notifications it sends back. The adapter (<c>Payments.Infrastructure.FakePsp</c>) owns HTTP,
/// keys, signatures and retries. Transient failures throw; functional answers are results.
/// </summary>
public interface IPaymentProvider
{
    /// <summary>
    /// Opens (or, with the same payment, finds again) the session the buyer pays in. Idempotency key: the payment's ID.
    /// </summary>
    /// <param name="payment">The pending payment.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The PSP's reference and the page the buyer goes to.</returns>
    Task<PaymentSession> OpenSessionAsync(Payment payment, CancellationToken cancellationToken);

    /// <summary>Cancels the session, unless the buyer already completed it. Idempotent.</summary>
    /// <param name="payment">The pending payment with a session.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>Cancelled, or already completed (its notification follows).</returns>
    Task<SessionCancellation> CancelSessionAsync(Payment payment, CancellationToken cancellationToken);

    /// <summary>Pays the whole amount back. Idempotency key: <c>refund-</c> + the payment's ID.</summary>
    /// <param name="payment">The succeeded payment.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The PSP's reference of the refund.</returns>
    Task<string> RefundAsync(Payment payment, CancellationToken cancellationToken);

    /// <summary>The request header that carries the notification's signature.</summary>
    string SignatureHeader { get; }

    /// <summary>Reads a notification the PSP sent (webhook): checks its signature and age first.</summary>
    /// <param name="body">The raw body, exactly as received.</param>
    /// <param name="signature">The signature header, if any.</param>
    /// <returns>The notification, or <see langword="null"/> when it is not authentic, too old or unreadable.</returns>
    ProviderNotification? ReadNotification(string body, string? signature);
}
