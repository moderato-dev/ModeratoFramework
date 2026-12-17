using Payments.Domain.Shared.Payments;
using Moderato.Domain;

namespace Payments.Domain.Payments;

/// <summary>A refund of a succeeded payment was asked for: the PSP is to pay it back.</summary>
/// <param name="PaymentId">The payment.</param>
/// <param name="OrderId">The order.</param>
/// <param name="Reason">Why.</param>
public sealed record RefundRequested(PaymentId PaymentId, OrderId OrderId, string Reason) : IDomainEvent;
