using Moderato.Results;

namespace Payments.Domain.Shared.Payments;

/// <summary>Only a succeeded payment can be refunded.</summary>
/// <param name="State">The payment's state.</param>
public sealed record PaymentNotRefundableError(PaymentState State) : StateConflictError("payments.not-refundable");
