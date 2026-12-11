namespace Payments.Application.Contracts;

/// <summary>The wire names of the integration events Payments publishes: <c>payments.&lt;kebab&gt;.v&lt;n&gt;</c>. Subscribe by these constants.</summary>
public static class PaymentsMessageTypes
{
    /// <summary><see cref="Payments.PaymentSucceededIntegrationEvent"/>: Reservations marks the order paid.</summary>
    public const string PaymentSucceeded = "payments.payment-succeeded.v1";

    /// <summary><see cref="Payments.PaymentFailedIntegrationEvent"/>: Reservations cancels the order.</summary>
    public const string PaymentFailed = "payments.payment-failed.v1";

    /// <summary><see cref="Payments.PaymentRefundedIntegrationEvent"/>.</summary>
    public const string PaymentRefunded = "payments.payment-refunded.v1";

    /// <summary><see cref="Payments.PaymentStartedIntegrationEvent"/> (Payments opens the PSP session from it).</summary>
    public const string PaymentStarted = "payments.payment-started.v1";

    /// <summary><see cref="Payments.RefundRequestedIntegrationEvent"/> (Payments asks the PSP for the refund from it).</summary>
    public const string RefundRequested = "payments.refund-requested.v1";
}
