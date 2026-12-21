using Moderato.Domain;
using Payments.Domain.Shared.Payments;

namespace Payments.Domain.Payments.Events;

/// <summary>The PSP paid the amount back.</summary>
/// <param name="PaymentId">The payment.</param>
/// <param name="OrderId">The order.</param>
/// <param name="AmountInCents">The amount refunded.</param>
/// <param name="Currency">ISO 4217.</param>
/// <param name="RefundedAt">When, UTC.</param>
public sealed record PaymentRefunded(
    PaymentId PaymentId,
    OrderId OrderId,
    int AmountInCents,
    string Currency,
    DateTimeOffset RefundedAt) : IDomainEvent;
