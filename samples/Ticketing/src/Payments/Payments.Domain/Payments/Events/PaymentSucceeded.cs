using Moderato.Domain;
using Payments.Domain.Shared.Payments;

namespace Payments.Domain.Payments.Events;

/// <summary>The PSP reported the money received.</summary>
/// <param name="PaymentId">The payment.</param>
/// <param name="OrderId">The order.</param>
/// <param name="AmountInCents">The amount paid.</param>
/// <param name="Currency">ISO 4217.</param>
/// <param name="SucceededAt">When, UTC.</param>
public sealed record PaymentSucceeded(
    PaymentId PaymentId,
    OrderId OrderId,
    int AmountInCents,
    string Currency,
    DateTimeOffset SucceededAt) : IDomainEvent;
