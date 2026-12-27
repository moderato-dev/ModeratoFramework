using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class ChangeOwnPasswordEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/account/password",
            ([FromBody] ChangeOwnPasswordRequest request, [FromServices] ChangeOwnPassword handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToNoContent(error => error switch
                {
                    WrongPasswordError e => Problems.Validation(e, nameof(ChangeOwnPasswordRequest.CurrentPassword)),
                    UnchangedPasswordError e => Problems.Validation(e, nameof(ChangeOwnPasswordRequest.NewPassword)),
                    NewPasswordRefusedError e => Problems.Validation(e, nameof(ChangeOwnPasswordRequest.NewPassword)),
                    _ => Problems.From(error),
                }))
           .WithName("ChangeOwnPassword")
           .WithSummary("Changes the password of the signed-in user, which ends every session, also this one.")
           .RequireAuthorization()
           .Audited("audit.identity.own-password-changed")
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
