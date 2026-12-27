using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;

namespace Moderato.Modules.Identity.Api;

internal sealed class GetOwnAccountEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/account",
            ([FromServices] ReadOwnAccount handler, HttpContext context, CancellationToken cancellationToken) =>
                handler.GetAsync(cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("GetOwnAccount")
           .WithSummary("The profile and the ways to sign in of the signed-in user.")
           .RequireAuthorization()
           .Produces<OwnAccountResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
