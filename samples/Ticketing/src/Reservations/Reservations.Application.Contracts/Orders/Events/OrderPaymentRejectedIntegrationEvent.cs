using Moderato.Contracts;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Contracts.Orders.Events;

/// <summary>
/// <c>reservations.order-payment-rejected.v1</c>: a successful payment the order did not accept (expired, cancelled,
/// already paid, wrong amount, …): Payments refunds it. Published once per payment. Partition key = order ID.
/// </summary>
/// <param name="OrderId">The order.</param>
/// <param name="PaymentId">The payment to refund.</param>
/// <param name="AmountInCents">The amount paid.</param>
/// <param name="Currency">ISO 4217, <c>EUR</c>.</param>
/// <param name="Reason">Why it was not accepted.</param>
/// <param name="RejectedAt">When, UTC.</param>
public sealed record OrderPaymentRejectedIntegrationEvent(
    OrderId OrderId,
    Guid PaymentId,
    int AmountInCents,
    string Currency,
    PaymentRejectionReason Reason,
    DateTimeOffset RejectedAt
) : IIntegrationEvent<OrderPaymentRejectedIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "reservations.order-payment-rejected.v1";
}
