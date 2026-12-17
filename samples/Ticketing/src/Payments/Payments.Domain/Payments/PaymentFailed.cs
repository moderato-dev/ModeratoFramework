using Payments.Domain.Shared.Payments;
using Moderato.Domain;

namespace Payments.Domain.Payments;

/// <summary>The PSP reported the payment failed or declined.</summary>
/// <param name="PaymentId">The payment.</param>
/// <param name="OrderId">The order.</param>
/// <param name="Reason">The PSP's reason.</param>
/// <param name="FailedAt">When, UTC.</param>
public sealed record PaymentFailed(PaymentId PaymentId, OrderId OrderId, string Reason, DateTimeOffset FailedAt) : IDomainEvent;
