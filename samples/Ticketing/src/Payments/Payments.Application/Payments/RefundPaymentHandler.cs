using Moderato.Results;
using Payments.Application.Contracts.Payments;
using Payments.Application.Payments.EventHandlers;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Application.Payments;

/// <summary>
/// RefundPayment (back office): asks for the refund of a succeeded payment; the PSP pays it back from the event
/// (<see cref="RefundAtProvider"/>).
/// </summary>
/// <param name="payments">The payments.</param>
public sealed class RefundPaymentHandler(
    IPaymentRepository payments
)
{
    /// <summary>Runs the use case.</summary>
    /// <param name="paymentId">The payment.</param>
    /// <param name="request">Why.</param>
    /// <param name="cancellationToken">Cancels the use case.</param>
    /// <returns>The payment (also when asked before), or why not.</returns>
    public async Task<Result<PaymentResponse, RefundPaymentError>> HandleAsync(
        PaymentId paymentId,
        RefundPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var payment = await payments.GetAsync(paymentId, cancellationToken);
        if (payment is null)
            return (RefundPaymentError)new PaymentErrors.NotFound();

        var requested = payment.RequestRefund(request.Reason);
        if (requested.IsFailure)
            return (RefundPaymentError)requested.Error;

        var saved = await payments.SaveAsync(payment, cancellationToken);
        if (saved.IsFailure)
            return (RefundPaymentError)saved.Error;

        return payment.ToResponse();
    }
}
