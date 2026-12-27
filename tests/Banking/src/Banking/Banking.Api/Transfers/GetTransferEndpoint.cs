using Banking.Application.Contracts.Transfers.Responses;
using Banking.Application.Contracts;
using Banking.Application.Transfers;
using Banking.Domain.Shared.Transfers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Transfers;

public sealed class GetTransferEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/transfers/{transferId}",
            ([FromRoute] TransferId transferId, [FromServices] GetTransferHandler handler, HttpContext context,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(new GetTransferQuery(transferId), cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetTransfer")
           .WithSummary("Reads a transfer and how far it is.")
           .RequireAuthorization(BankingPermissions.AccountsTransact)
           .Produces<TransferResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
