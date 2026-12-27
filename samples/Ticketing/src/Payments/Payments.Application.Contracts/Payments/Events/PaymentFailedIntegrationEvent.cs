using Moderato.Contracts;
using Payments.Domain.Shared.Payments;

namespace Payments.Application.Contracts.Payments.Events;

/// <summary>
/// <c>payments.payment-failed.v1</c>: the payment for an order was declined or failed at the PSP. Partition key = order
/// ID.
/// </summary>
/// <param name="OrderId">The order.</param>
/// <param name="PaymentId">The payment.</param>
/// <param name="Reason">The PSP's reason, e.g. <c>card-declined</c>.</param>
/// <param name="FailedAt">When, UTC.</param>
public sealed record PaymentFailedIntegrationEvent(
    OrderId OrderId,
    PaymentId PaymentId,
    string Reason,
    DateTimeOffset FailedAt
) : IIntegrationEvent<PaymentFailedIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "payments.payment-failed.v1";
}
