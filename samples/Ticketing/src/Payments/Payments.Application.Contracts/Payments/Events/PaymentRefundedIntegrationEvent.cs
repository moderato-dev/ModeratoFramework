using Moderato.Contracts;
using Payments.Domain.Shared.Payments;

namespace Payments.Application.Contracts.Payments.Events;

/// <summary>
/// <c>payments.payment-refunded.v1</c>: the PSP paid the amount of a payment back. Partition key = order ID.
/// </summary>
/// <param name="OrderId">The order.</param>
/// <param name="PaymentId">The payment.</param>
/// <param name="AmountInCents">The amount refunded.</param>
/// <param name="Currency">ISO 4217, <c>EUR</c>.</param>
/// <param name="RefundedAt">When, UTC.</param>
public sealed record PaymentRefundedIntegrationEvent(
    OrderId OrderId,
    PaymentId PaymentId,
    int AmountInCents,
    string Currency,
    DateTimeOffset RefundedAt
) : IIntegrationEvent<PaymentRefundedIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "payments.payment-refunded.v1";
}
