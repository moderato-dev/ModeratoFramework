using Moderato.Results;

namespace Payments.Domain.Shared.Payments;

/// <summary>Only a succeeded payment can be refunded (422).</summary>
/// <param name="State">The payment's state.</param>
public sealed record PaymentNotRefundableError(PaymentState State) : DomainError("payments.not-refundable");
