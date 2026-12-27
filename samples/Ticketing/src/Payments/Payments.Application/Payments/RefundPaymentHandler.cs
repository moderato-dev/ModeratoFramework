using Moderato.Authorization;
using Moderato.Results;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Application.Payments;

[OnlyInApp]
public sealed class RefundPaymentHandler(
    IPaymentRepository payments
)
{
    public async Task<Result<PaymentResponse, RefundPaymentError>> HandleAsync(
        PaymentId paymentId,
        RefundPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var payment = await payments.GetAsync(paymentId, cancellationToken);
        if (payment is null)
            return new PaymentErrors.NotFound();

        var requested = payment.RequestRefund(request.Reason);
        if (requested.IsFailure)
            return requested.Failure;

        var saved = await payments.SaveAsync(payment, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return payment.ToResponse();
    }
}
