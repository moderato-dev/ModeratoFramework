namespace Payments.Domain.Payments;

public interface IPaymentProvider
{
    Task<PaymentSession> OpenSessionAsync(Payment payment, CancellationToken cancellationToken);
    Task<SessionCancellation> CancelSessionAsync(Payment payment, CancellationToken cancellationToken);
    Task<string> RefundAsync(Payment payment, CancellationToken cancellationToken);

    string SignatureHeader { get; }

    ProviderNotification? ReadNotification(string body, string? signature);
}
