using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Api;
using Moderato.Modules.Identity.Contracts;
using Moderato.ServiceDefaults;

namespace Moderato.Modules.Identity.TwoFactor;

internal static class TwoFactorEndpoints
{
    public static void Map(IEndpointRouteBuilder app, TwoFactorWaysBackBuilder waysBack)
    {
        app.MapGet("/account/two-factor",
            ([FromServices] ManageOwnTwoFactor handler, CancellationToken cancellationToken) =>
                handler.GetAsync(cancellationToken).ToOk())
           .WithName("GetOwnTwoFactor")
           .WithSummary("The second step of the signed-in user.")
           .RequireAuthorization()
           .Produces<OwnTwoFactorResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound);
        app.MapPost("/account/two-factor/authenticator/start",
            ([FromBody] ConfirmPasswordRequest request, [FromServices] ManageOwnTwoFactor handler,
             HttpContext context) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return handler.StartAuthenticatorAsync(request).ToResult(ok => TypedResults.Ok(ok), ToProblem);
            })
           .WithName("StartOwnAuthenticator")
           .WithSummary("Gives a key for a new authenticator app; nothing changes until its first code.")
           .RequireAuthorization()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.authenticator-started")
           .Produces<NewAuthenticatorResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        app.MapPost("/account/two-factor/authenticator",
            ([FromBody] SetAuthenticatorRequest request, [FromServices] ManageOwnTwoFactor handler,
             HttpContext context, CancellationToken cancellationToken) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return handler.SetAuthenticatorAsync(request, cancellationToken)
                    .ToResult(ok => TypedResults.Ok(ok), ToProblem);
            })
           .WithName("SetOwnAuthenticator")
           .WithSummary("Turns the second step on with the first code of the authenticator app.")
           .RequireAuthorization()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.authenticator-set")
           .Produces<RecoveryCodesResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound);
        app.MapPost("/account/two-factor/turn-off",
            ([FromBody] ConfirmPasswordRequest request, [FromServices] ManageOwnTwoFactor handler,
             CancellationToken cancellationToken) =>
                handler.TurnOffAsync(request, cancellationToken).ToNoContent(ToProblem))
           .WithName("TurnOffOwnTwoFactor")
           .WithSummary("Turns the second step of the signed-in user off.")
           .RequireAuthorization()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.two-factor-turned-off")
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        if (waysBack.HasRecoveryCodes)
            MapRecoveryCodes(app);

        if (waysBack.HasAdministratorReset)
            MapAdministratorReset(app);
    }

    private static void MapRecoveryCodes(IEndpointRouteBuilder app) =>
        app.MapPost("/account/two-factor/recovery-codes",
            ([FromBody] ConfirmPasswordRequest request, [FromServices] ManageOwnTwoFactor handler,
             HttpContext context, CancellationToken cancellationToken) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return handler.ReplaceRecoveryCodesAsync(request, cancellationToken)
                    .ToResult(ok => TypedResults.Ok(ok), ToProblem);
            })
           .WithName("ReplaceOwnRecoveryCodes")
           .WithSummary("Makes new recovery codes, shown once; the old ones stop working.")
           .RequireAuthorization()
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Audited("audit.identity.recovery-codes-replaced")
           .Produces<RecoveryCodesResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static void MapAdministratorReset(IEndpointRouteBuilder app) =>
        app.MapPost("/users/{userId}/two-factor/reset",
            ([FromRoute] AppUserId userId, [FromServices] ResetTwoFactorOfUser handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(new ResetTwoFactorOfUserCommand(userId), cancellationToken).ToNoContent())
           .WithName("ResetTwoFactor")
           .WithSummary("Takes the second step of a local account away: the user is signed out everywhere, gets a mail "
               + "and sets up a new one at the next sign-in.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersResetTwoFactor)
           .Audited("audit.identity.two-factor-reset")
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static IResult ToProblem(OwnTwoFactorError error) => error switch
    {
        WrongPasswordError e => Problems.Validation(e, nameof(ConfirmPasswordRequest.CurrentPassword)),
        AuthenticatorCodeWrongError e => Problems.Validation(e, nameof(SetAuthenticatorRequest.Code)),
        _ => Problems.From(error),
    };
}
