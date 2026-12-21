namespace Payments.Domain.Payments;

public sealed record PaymentSession(string Reference, Uri RedirectUrl);
