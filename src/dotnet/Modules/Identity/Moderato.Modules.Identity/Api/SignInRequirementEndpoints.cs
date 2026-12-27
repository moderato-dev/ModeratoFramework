using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Problems = Moderato.AspNetCore.ProblemDetails.Problems;

namespace Moderato.Modules.Identity.Api;

internal sealed class SignInRequirementEndpoints : IEndpoint
{
    private const string Path = "/sign-in-requirements";

    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGetAndHead(Path,
            async ([FromServices] ManageSignInRequirements handler, CancellationToken cancellationToken) =>
                handler.CanChange
                    ? TypedResults.Ok(await handler.ReadAsync(cancellationToken))
                    : (IResult)TypedResults.Forbid())
           .WithName("GetSignInRequirements")
           .WithSummary("Reads which roles need a second step at the sign-in.")
           .RequireAnyPermission(BffPermissions.SettingsManageTenant, BffPermissions.SettingsManagePlatform)
           .Produces<SignInRequirementsResponse>();

        // The second step of the administrator proves that it works here: nobody locks the last administrator out.
        app.MapPut(Path,
            async ([FromBody] ChangeSignInRequirementsRequest request,
             [FromServices] ManageSignInRequirements handler, CancellationToken cancellationToken) =>
                handler.CanChange
                    ? await handler.ChangeAsync(request, cancellationToken).ToNoContent(error => error switch
                    {
                        UnknownRolesError e => Problems.Validation(
                            e,
                            nameof(ChangeSignInRequirementsRequest.SecondStepRoles)),
                        _ => Problems.From(error),
                    })
                    : TypedResults.Forbid())
           .WithName("ChangeSignInRequirements")
           .WithSummary("Changes which roles need a second step; those of the app always do.")
           .RequireAnyPermission(BffPermissions.SettingsManageTenant, BffPermissions.SettingsManagePlatform)
           .RequireSignIn(SignInRequirement.SecondStep)
           .Audited("audit.identity.sign-in-requirements-changed")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status401Unauthorized)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }
}
