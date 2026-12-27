using Moderato.Contracts;
using Payments.Domain.Shared.Payments;

namespace Payments.Application.Contracts.Payments.Events;

/// <summary>
/// <c>payments.payment-started.v1</c>: a payment was created; Payments opens its PSP session from it (own follow-up).
/// Partition key = order ID.
/// </summary>
/// <param name="PaymentId">The payment.</param>
/// <param name="OrderId">The order.</param>
public sealed record PaymentStartedIntegrationEvent(
    PaymentId PaymentId,
    OrderId OrderId) : IIntegrationEvent<PaymentStartedIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "payments.payment-started.v1";
}
