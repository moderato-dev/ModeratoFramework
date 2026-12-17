using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Moderato.Results;

namespace Payments.Application.Payments.GetPayment;

/// <summary>GetPaymentForOrder: the order's payment for its customer or the back office; for anyone else it does not exist.</summary>
/// <param name="payments">The payments.</param>
public sealed class GetPaymentForOrderHandler(IPaymentRepository payments)
{
    /// <summary>Reads the payment.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="access">Who asks.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The payment, or not found.</returns>
    public async Task<Result<PaymentResponse, PaymentNotFoundError>> HandleAsync(OrderId orderId, PaymentAccess access, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(access);
        var payment = await payments.FindByOrderAsync(orderId, cancellationToken);
        if (payment is null || !access.CanAccess(payment)) return new PaymentNotFoundError();
        return PaymentMapping.ToResponse(payment);
    }
}
