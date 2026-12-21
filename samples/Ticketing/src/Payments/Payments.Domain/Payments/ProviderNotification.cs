using Payments.Domain.Shared.Payments;

namespace Payments.Domain.Payments;

/// <summary>An authentic notification from the PSP about a session.</summary>
/// <param name="EventId">The PSP's ID of the notification: a redelivery has the same.</param>
/// <param name="MerchantAccount">The merchant account the session was opened for (the organiser).</param>
/// <param name="PaymentId">The payment the session was opened for.</param>
/// <param name="Kind">What happened.</param>
/// <param name="Reason">Why it failed, when it did.</param>
public sealed record ProviderNotification(
    string EventId,
    string MerchantAccount,
    PaymentId PaymentId,
    ProviderNotificationKind Kind,
    string? Reason);
