using Moderato.Domain;
using Payments.Domain.Shared.Payments;

namespace Payments.Domain.Payments.Events;

public sealed record PaymentRefunded(
    PaymentId PaymentId,
    OrderId OrderId,
    int AmountInCents,
    string Currency,
    DateTimeOffset RefundedAt
) : IDomainEvent;
