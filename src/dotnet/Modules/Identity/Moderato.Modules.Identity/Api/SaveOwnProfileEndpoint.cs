using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class SaveOwnProfileEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/account/profile",
            ([FromBody] SaveOwnProfileRequest request, IfMatchVersion expected, [FromServices] SaveOwnProfile handler,
             HttpContext context, CancellationToken cancellationToken) =>
                handler.HandleAsync(new SaveOwnProfileCommand(request, expected.Version), cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context),
                    error => error switch
                    {
                        InvalidProfileNameError e => Problems.Validation(e, nameof(SaveOwnProfileRequest.Name)),
                        UnknownLanguageError e => Problems.Validation(e, nameof(SaveOwnProfileRequest.Language)),
                        UnknownTimeZoneError e => Problems.Validation(e, nameof(SaveOwnProfileRequest.TimeZone)),
                        InvalidProfileFieldError e => Problems.Validation(
                            e,
                            $"{nameof(SaveOwnProfileRequest.Fields)}.{e.Key}"),
                        _ => Problems.From(error),
                    }))
           .WithName("SaveOwnProfile")
           .WithSummary("Changes the profile of the signed-in user (If-Match required).")
           .RequireAuthorization()
           .RequireIfMatch()
           .Audited("audit.identity.own-profile-changed")
           .Produces<OwnAccountResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
