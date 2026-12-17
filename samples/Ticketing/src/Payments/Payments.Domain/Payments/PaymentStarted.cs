using Payments.Domain.Shared.Payments;
using Moderato.Domain;

namespace Payments.Domain.Payments;

/// <summary>A payment was created for an order: a session at the PSP is to be opened.</summary>
/// <param name="PaymentId">The payment.</param>
/// <param name="OrderId">The order.</param>
public sealed record PaymentStarted(PaymentId PaymentId, OrderId OrderId) : IDomainEvent;
