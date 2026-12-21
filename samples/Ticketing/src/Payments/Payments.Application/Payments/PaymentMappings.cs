using System.Linq.Expressions;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;

namespace Payments.Application.Payments;

public static class PaymentMappings
{
    public static readonly Expression<Func<Payment, PaymentListItem>> ToListItem = p => new PaymentListItem
    {
        PaymentId = p.Id,
        OrderId = p.OrderId,
        CustomerId = p.CustomerId,
        State = p.State,
        AmountInCents = p.AmountInCents,
        Currency = p.Currency,
        StartedAt = p.StartedAt,
    };

    public static PaymentResponse ToResponse(this Payment payment)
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
