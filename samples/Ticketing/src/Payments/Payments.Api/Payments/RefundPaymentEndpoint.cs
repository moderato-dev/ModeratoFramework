using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Idempotency.AspNetCore;
using Payments.Application.Contracts.Payments.Requests;
using Payments.Application.Contracts.Payments.Responses;
using Payments.Application.Contracts;
using Payments.Application.Payments;
using Payments.Domain.Shared.Payments;

namespace Payments.Api.Payments;

public sealed class RefundPaymentEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/{paymentId}/refund",
            (
                [FromRoute] PaymentId paymentId,
                [FromBody] RefundPaymentRequest request,
                [FromServices] RefundPaymentHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(new RefundPaymentCommand(paymentId, request), cancellationToken)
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
