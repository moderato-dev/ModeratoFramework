using Payments.Application.Contracts;
using Payments.Application.Contracts.Payments;
using Payments.Application.Payments.RefundPayment;
using Payments.Domain.Shared.Payments;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Results;

namespace Payments.Api.Payments.RefundPayment;

/// <summary>
/// <c>POST /payments/{paymentId}/refund</c> with <c>Idempotency-Key</c>: asks for the full refund of a succeeded payment (back office);
/// 202: the PSP pays it back asynchronously, the payment then reads <c>Refunded</c>.
/// </summary>
public sealed class RefundPaymentEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/{paymentId}/refund", HandleAsync)
           .WithName("RefundPayment")
           .WithSummary("Asks for the full refund of a succeeded payment; the PSP pays it back asynchronously (202).")
           .RequireAuthorization(PaymentsPermissions.Refund)
           .RequireIdempotencyKey()
           .Audited("audit.payments.refund-requested", (RefundPaymentRequest request) => new() { ["reason"] = request.Reason })
           .Produces<PaymentResponse>(StatusCodes.Status202Accepted)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        PaymentId paymentId, RefundPaymentRequest request, RefundPaymentHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(paymentId, request, cancellationToken)).Match(
            ok => TypedResults.Accepted($"/payments/orders/{ok.OrderId}/payment", ok),
            error => error switch
            {
                PaymentNotFoundError e => problems.Create(e, StatusCodes.Status404NotFound),
                PaymentNotRefundableError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
                ConcurrencyConflictError e => problems.Create(e, StatusCodes.Status409Conflict),
            });
}
