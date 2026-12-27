using Moderato.Contracts;
using Payments.Domain.Shared.Payments;

namespace Payments.Application.Contracts.Payments.Events;

/// <summary>
/// <c>payments.refund-requested.v1</c>: a refund was asked for; Payments asks the PSP from it (own follow-up).
/// Partition key = order ID.
/// </summary>
/// <param name="PaymentId">The payment.</param>
/// <param name="OrderId">The order.</param>
/// <param name="Reason">Why.</param>
public sealed record RefundRequestedIntegrationEvent(
    PaymentId PaymentId,
    OrderId OrderId,
    string Reason) : IIntegrationEvent<RefundRequestedIntegrationEvent>
{
    /// <summary>The wire name; a breaking body change is a new type with <c>.v2</c>.</summary>
    public static string MessageType => "payments.refund-requested.v1";
}
