using Payments.Domain.Shared.Payments;
using Moderato.Contracts;

namespace Payments.Application.Contracts.Payments;

/// <summary><c>payments.refund-requested.v1</c>: a refund was asked for; Payments asks the PSP from it (own follow-up). Partition key = order ID.</summary>
/// <param name="PaymentId">The payment.</param>
/// <param name="OrderId">The order.</param>
/// <param name="Reason">Why.</param>
public sealed record RefundRequestedIntegrationEvent(PaymentId PaymentId, OrderId OrderId, string Reason) : IIntegrationEvent;
