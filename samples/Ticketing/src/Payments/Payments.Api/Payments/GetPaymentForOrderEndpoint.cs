using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Payments.Application.Contracts.Payments.Responses;
using Payments.Application.Payments;
using Payments.Domain.Shared.Payments;

namespace Payments.Api.Payments;

public sealed class GetPaymentForOrderEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/orders/{orderId}/payment",
            async ([FromRoute] OrderId orderId, [FromServices] GetPaymentForOrderHandler handler,
                   HttpContext context, CancellationToken cancellationToken) =>
                await handler.HandleAsync(new GetPaymentForOrderQuery(orderId), cancellationToken)
                    .ToResult(ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetPaymentForOrder")
           .WithSummary(
               "Reads the payment of an order: where it is and the PSP page the buyer pays on; its customer's, or any "
               + "with payments.read.")
           .RequireAuthorization()
           .Produces<PaymentResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
