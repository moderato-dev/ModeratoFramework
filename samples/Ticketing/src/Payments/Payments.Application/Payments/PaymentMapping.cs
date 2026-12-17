using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;

namespace Payments.Application.Payments;

/// <summary>Payment → its contract.</summary>
public static class PaymentMapping
{
    /// <summary>The payment as the API shows it.</summary>
    /// <param name="payment">The payment.</param>
    /// <returns>The response.</returns>
    public static PaymentResponse ToResponse(Payment payment)
    {
        ArgumentNullException.ThrowIfNull(payment);
        return new PaymentResponse
        {
            PaymentId = payment.Id,
            OrderId = payment.OrderId,
            State = payment.State,
            AmountInCents = payment.AmountInCents,
            Currency = payment.Currency,
            RedirectUrl = payment.RedirectUrl,
            FailureReason = payment.FailureReason,
            IsRefundRequested = payment.IsRefundRequested,
            StartedAt = payment.StartedAt,
            CompletedAt = payment.CompletedAt,
            RefundedAt = payment.RefundedAt,
            Version = payment.Version,
        };
    }
}
