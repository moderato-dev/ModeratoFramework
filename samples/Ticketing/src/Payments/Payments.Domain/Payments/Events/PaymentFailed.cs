using Moderato.Domain;
using Payments.Domain.Shared.Payments;

namespace Payments.Domain.Payments.Events;

public sealed record PaymentFailed(
    PaymentId PaymentId,
    OrderId OrderId,
    string Reason,
    DateTimeOffset FailedAt
) : IDomainEvent;
