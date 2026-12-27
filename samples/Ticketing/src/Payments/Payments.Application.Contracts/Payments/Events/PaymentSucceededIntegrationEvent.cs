using Moderato.Contracts;
using Payments.Domain.Shared.Payments;

namespace Payments.Application.Contracts.Payments.Events;

/// <summary>
/// <c>payments.payment-succeeded.v1</c>: the PSP received the money for an order. Partition key = order ID.
/// </summary>
/// <param name="OrderId">The order.</param>
/// <param name="PaymentId">The payment.</param>
/// <param name="AmountInCents">The amount paid, in cents of <paramref name="Currency"/>.</param>
/// <param name="Currency">ISO 4217, <c>EUR</c>.</param>
/// <param name="SucceededAt">When, UTC.</param>
public sealed record PaymentSucceededIntegrationEvent(
    OrderId OrderId,
    PaymentId PaymentId,
    int AmountInCents,
    string Currency,
    DateTimeOffset SucceededAt
) : IIntegrationEvent<PaymentSucceededIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "payments.payment-succeeded.v1";
}
