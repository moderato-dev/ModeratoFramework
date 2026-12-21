using Microsoft.AspNetCore.Authorization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Results;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Application.Payments;

public sealed class GetPaymentForOrderHandler(
    IPaymentRepository payments,
    ICurrentUser user,
    IAuthorizationService authorization
)
{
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
