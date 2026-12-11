namespace Reservations.Application.Contracts;

/// <summary>The wire names of the integration events Reservations publishes: <c>reservations.&lt;kebab&gt;.v&lt;n&gt;</c>. Subscribe by these constants.</summary>
public static class ReservationsMessageTypes
{
    /// <summary><see cref="Orders.OrderPlacedIntegrationEvent"/> (Reservations schedules the hold's expiry from it).</summary>
    public const string OrderPlaced = "reservations.order-placed.v1";

    /// <summary><see cref="Orders.OrderCheckoutRequestedIntegrationEvent"/>: Payments starts a payment.</summary>
    public const string OrderCheckoutRequested = "reservations.order-checkout-requested.v1";

    /// <summary><see cref="Orders.OrderCancelledIntegrationEvent"/>: Payments refunds a paid order.</summary>
    public const string OrderCancelled = "reservations.order-cancelled.v1";

    /// <summary><see cref="Orders.OrderExpiredIntegrationEvent"/>.</summary>
    public const string OrderExpired = "reservations.order-expired.v1";

    /// <summary><see cref="Orders.OrderPaidIntegrationEvent"/>.</summary>
    public const string OrderPaid = "reservations.order-paid.v1";

    /// <summary><see cref="Orders.OrderPaymentRejectedIntegrationEvent"/>: Payments refunds the payment.</summary>
    public const string OrderPaymentRejected = "reservations.order-payment-rejected.v1";

    /// <summary><see cref="DiscountCodes.DiscountCodeUsedIntegrationEvent"/> (Reservations counts the redemption from it).</summary>
    public const string DiscountCodeUsed = "reservations.discount-code-used.v1";
}
