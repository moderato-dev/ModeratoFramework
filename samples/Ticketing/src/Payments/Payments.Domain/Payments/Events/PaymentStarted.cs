using Moderato.Domain;
using Payments.Domain.Shared.Payments;

namespace Payments.Domain.Payments.Events;

public sealed record PaymentStarted(PaymentId PaymentId, OrderId OrderId) : IDomainEvent;
