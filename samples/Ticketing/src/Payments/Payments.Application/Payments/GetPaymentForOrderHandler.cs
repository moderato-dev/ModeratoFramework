using Microsoft.AspNetCore.Authorization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Results;
using Payments.Application.Contracts.Payments.Responses;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Application.Payments;

public sealed record GetPaymentForOrderQuery(OrderId OrderId) : IQuery<Result<PaymentResponse, PaymentErrors.NotFound>>;

public sealed class GetPaymentForOrderHandler(
    IPaymentRepository payments,
    ICurrentUser user,
    IAuthorizationService authorization
) : IQueryHandler<GetPaymentForOrderQuery, Result<PaymentResponse, PaymentErrors.NotFound>>
{
    public async Task<Result<PaymentResponse, PaymentErrors.NotFound>> HandleAsync(
        GetPaymentForOrderQuery query,
        CancellationToken cancellationToken)
    {
        var payment = await payments.FindByOrderAsync(query.OrderId, cancellationToken);
        if (payment is null || !await authorization.CanAsync(user.Principal, payment, PaymentOperations.Read))
            return new PaymentErrors.NotFound();

        return payment.ToResponse();
    }
}
