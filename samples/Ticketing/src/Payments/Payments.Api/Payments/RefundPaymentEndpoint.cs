using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;
using Payments.Application.Contracts;
using Payments.Application.Contracts.Payments;
using Payments.Application.Payments;
using Payments.Domain.Shared.Payments;

namespace Payments.Api.Payments;

/// <summary>
/// <c>POST /api/payments/{paymentId}/refund</c> with <c>Idempotency-Key</c>: asks for the full refund of a succeeded
/// payment (back office); 202: the PSP pays it back asynchronously, the payment then reads <c>Refunded</c>.
/// </summary>
public sealed class RefundPaymentEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/{paymentId}/refund",
            (
                [FromRoute] PaymentId paymentId,
                [FromBody] RefundPaymentRequest request,
                [FromServices] RefundPaymentHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(paymentId, request, cancellationToken)
                    .ToResult(
                        ok => TypedResults.AcceptedAtRoute(ok, "GetPaymentForOrder", new { orderId = ok.OrderId })))
           .WithName("RefundPayment")
           .WithSummary("Asks for the full refund of a succeeded payment; the PSP pays it back asynchronously (202).")
           .RequireAuthorization(PaymentsPermissions.Refund)
           .RequireIdempotencyKey()
           .Audited(
               "audit.payments.refund-requested",
               (RefundPaymentRequest request) => new() { ["reason"] = request.Reason })
           .Produces<PaymentResponse>(StatusCodes.Status202Accepted)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
}
