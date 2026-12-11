using Payments.Application.Contracts.Payments;
using Payments.Application.Payments.GetPayment;
using Payments.Domain.Shared.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Context;

namespace Payments.Api.Payments.GetPaymentForOrder;

/// <summary>
/// <c>GET|HEAD /payments/orders/{orderId}/payment</c>: the order's payment (state, the PSP's page to pay on) for the order's customer
/// or the back office (<c>payments.read</c>); others: 404. ETag = version.
/// </summary>
public sealed class GetPaymentForOrderEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/orders/{orderId}/payment", HandleAsync)
           .WithName("GetPaymentForOrder")
           .WithSummary("Reads the payment of an order: where it is and the PSP page the buyer pays on; its customer's, or any with payments.read.")
           .RequireAuthorization()
           .Produces<PaymentResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);

    private static async Task<IResult> HandleAsync(
        OrderId orderId, GetPaymentForOrderHandler handler, ICurrentUser user, IAuthorizationService authorization, IProblemFactory problems,
        HttpContext context, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(orderId, await PaymentCallers.ReaderAsync(user, context.User, authorization), cancellationToken)).Match(
            ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
            error => problems.Create(error, StatusCodes.Status404NotFound));
}
