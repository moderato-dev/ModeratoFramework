using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Contracts;
using Moderato.ServiceDefaults;

namespace Moderato.Modules.Identity.Passkeys;

internal static class PasskeyEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/account/passkeys", ([FromServices] ManageOwnPasskeys handler) => handler.GetAsync().ToOk())
           .WithName("ListOwnPasskeys")
           .WithSummary("The passkeys of the signed-in user.")
           .RequireAuthorization()
           .Produces<OwnPasskeysResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound);
        app.MapPost("/account/passkeys/start",
            ([FromBody] StartPasskeyRequest request, [FromServices] ManageOwnPasskeys handler, HttpContext context) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return handler.StartAsync(request, context).ToResult(ok => TypedResults.Ok(ok), ToProblem);
            })
           .WithName("StartOwnPasskey")
           .WithSummary("Gives the browser what it needs to make a passkey.")
           .RequireAuthorization()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.passkey-started")
           .Produces<NewPasskeyResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        app.MapPost("/account/passkeys",
            ([FromBody] AddPasskeyRequest request, [FromServices] ManageOwnPasskeys handler, HttpContext context,
             CancellationToken cancellationToken) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return handler.AddAsync(request, context, cancellationToken)
                    .ToResult(ok => TypedResults.Ok(ok), ToProblem);
            })
           .WithName("AddOwnPasskey")
           .WithSummary("Adds the passkey the browser made.")
           .RequireAuthorization()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.passkey-added")
           .Produces<PasskeyAddedResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict);
        app.MapPost("/account/passkeys/{passkeyId}/remove",
            ([FromRoute] string passkeyId, [FromBody] RemovePasskeyRequest request,
             [FromServices] ManageOwnPasskeys handler, CancellationToken cancellationToken) =>
                handler.RemoveAsync(passkeyId, request, cancellationToken).ToNoContent(ToProblem))
           .WithName("RemoveOwnPasskey")
           .WithSummary("Removes a passkey: it cannot sign in any more.")
           .RequireAuthorization()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.passkey-removed")
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static IResult ToProblem(OwnPasskeyError error) => error switch
    {
        WrongPasswordError e => Problems.Validation(e, nameof(StartPasskeyRequest.CurrentPassword)),
        _ => Problems.From(error),
    };
}
