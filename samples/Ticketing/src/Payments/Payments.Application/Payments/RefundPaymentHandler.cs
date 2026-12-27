using Moderato.Auditing.Abstractions;
using Moderato.Authorization;
using Moderato.Contracts;
using Moderato.Results;
using Payments.Application.Contracts.Payments.Requests;
using Payments.Application.Contracts.Payments.Responses;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;
using Payments.Domain.Shared.Payments.Errors;

namespace Payments.Application.Payments;

public sealed record RefundPaymentCommand(PaymentId PaymentId, RefundPaymentRequest Request);

[OnlyInApp]
public sealed class RefundPaymentHandler(
    IPaymentRepository payments,
    IAuditScopeFactory audits
) : ICommandHandler<RefundPaymentCommand, Result<PaymentResponse, RefundPaymentError>>
{
    public async Task<Result<PaymentResponse, RefundPaymentError>> HandleAsync(
        RefundPaymentCommand command,
        CancellationToken cancellationToken)
    {
        var payment = await payments.GetAsync(command.PaymentId, cancellationToken);
        if (payment is null)
            return new PaymentErrors.NotFound();

        var requested = payment.RequestRefund(command.Request.Reason);
        if (requested.IsFailure)
            return requested.Failure;

        using var audit = audits.Begin("audit.payments.refund-requested", ("reason", command.Request.Reason));

        var saved = await payments.SaveAsync(payment, cancellationToken);
        if (saved.IsFailure)
            return saved.Failure;

        return payment.ToResponse();
    }
}
