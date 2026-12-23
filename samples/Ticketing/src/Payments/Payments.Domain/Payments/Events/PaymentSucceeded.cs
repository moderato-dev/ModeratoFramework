using Moderato.Domain;
using Payments.Domain.Shared.Payments;

namespace Payments.Domain.Payments.Events;

public sealed record PaymentSucceeded(
    PaymentId PaymentId,
    OrderId OrderId,
    int AmountInCents,
    string Currency,
    DateTimeOffset SucceededAt
) : IDomainEvent;
