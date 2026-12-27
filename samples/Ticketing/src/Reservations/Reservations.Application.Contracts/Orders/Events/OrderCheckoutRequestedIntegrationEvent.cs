using Moderato.Contracts;
using Reservations.Domain.Shared.Orders;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Contracts.Orders.Events;

/// <summary>
/// <c>reservations.order-checkout-requested.v1</c>: the buyer asked to pay; the amount is fixed. A payment that
/// succeeds after <paramref name="ExpiresAt"/> is rejected (<see cref="OrderPaymentRejectedIntegrationEvent"/>).
/// Partition key = order ID.
/// </summary>
/// <param name="OrderId">The order.</param>
/// <param name="PerformanceId">The performance.</param>
/// <param name="AmountInCents">The amount to pay, in cents of <paramref name="Currency"/>.</param>
/// <param name="Currency">ISO 4217, <c>EUR</c>.</param>
/// <param name="BuyerEmail">The buyer's email (personal data).</param>
/// <param name="BuyerName">The buyer's name (personal data).</param>
/// <param name="ExpiresAt">Pay before this time, UTC.</param>
public sealed record OrderCheckoutRequestedIntegrationEvent(
    OrderId OrderId,
    PerformanceId PerformanceId,
    int AmountInCents,
    string Currency,
    string BuyerEmail,
    string BuyerName,
    DateTimeOffset ExpiresAt
) : IIntegrationEvent<OrderCheckoutRequestedIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "reservations.order-checkout-requested.v1";
}
