using Microsoft.AspNetCore.Authorization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Results;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Application.Payments;

/// <summary>
/// GetPaymentForOrder: the order's payment for its customer or the back office; for anyone else it does not exist.
/// </summary>
/// <param name="payments">The payments.</param>
/// <param name="user">The current user.</param>
/// <param name="authorization">Decides with <see cref="PaymentAuthorizationHandler"/>.</param>
public sealed class GetPaymentForOrderHandler(
    IPaymentRepository payments,
    ICurrentUser user,
    IAuthorizationService authorization
)
{
    /// <summary>Reads the payment.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The payment, or not found.</returns>
    public async Task<Result<PaymentResponse, PaymentErrors.NotFound>> HandleAsync(
        OrderId orderId,
        CancellationToken cancellationToken)
    {
        var payment = await payments.FindByOrderAsync(orderId, cancellationToken);
        if (payment is null || !await authorization.CanAsync(user.Principal, payment, PaymentOperations.Read))
            return new PaymentErrors.NotFound();

        return payment.ToResponse();
    }
}
