using System.ComponentModel.DataAnnotations;
using Payments.Domain.Shared.Payments;

namespace Payments.Application.Contracts.Payments.Requests;

/// <summary>Refund a succeeded payment in full.</summary>
public sealed record RefundPaymentRequest
{
    /// <summary>Why (kept with the payment and in the audit trail).</summary>
    /// <example>Customer complaint #1234</example>
    [Required]
    [StringLength(PaymentConstants.ReasonMaxLength, MinimumLength = 1)]
    public required string Reason { get; init; }
}
