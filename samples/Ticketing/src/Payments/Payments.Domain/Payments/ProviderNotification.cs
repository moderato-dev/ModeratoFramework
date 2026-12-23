using Payments.Domain.Shared.Payments;

namespace Payments.Domain.Payments;

public sealed record ProviderNotification(
    string EventId,
    string MerchantAccount,
    PaymentId PaymentId,
    ProviderNotificationKind Kind,
    string? Reason
);
