using Moderato.Domain;
using Payments.Domain.Shared.Payments;

namespace Payments.Domain.Payments.Events;

/// <summary>A refund of a succeeded payment was asked for: the PSP is to pay it back.</summary>
/// <param name="PaymentId">The payment.</param>
/// <param name="OrderId">The order.</param>
/// <param name="Reason">Why.</param>
public sealed record RefundRequested(PaymentId PaymentId, OrderId OrderId, string Reason) : IDomainEvent;
