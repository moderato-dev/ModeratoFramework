using Catalog.Application.Contracts.SigningUp.Requests;
using Catalog.Application.Contracts.SigningUp.Responses;
using Catalog.Domain.Shared.Halls.Errors;
using Microsoft.AspNetCore.Mvc;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Tenants.Contracts;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.ServiceDefaults;

namespace Ticketing.Host.SigningUp;

public sealed class SignUpEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/sign-up",
            (
                [FromBody] SignUpRequest request,
                [FromServices] SignUpOrganisationHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToOk(
                    error => error switch
                    {
                        InvalidTenantNameError e => Problems.Validation(e, nameof(SignUpRequest.OrganisationName)),
                        InvalidAdminEmailError e => Problems.Validation(e, nameof(SignUpRequest.AdminEmail)),
                        HallErrors.InvalidName e => Problems.Validation(e, nameof(SignUpRequest.HallName)),
                        TenantSlugTakenError e => Problems.From(e, nameof(SignUpRequest.Slug)),
                        _ => Problems.From(error),
                    }))
           .WithName("SignUp")
           .WithTags("SignUp")
           .WithSummary("Creates an organisation with its first admin and first hall; anyone may call it.")
           .AllowAnonymous()
           .SkipTenantResolution()
           .Audited("audit.organisations.signed-up")
           .RequireRateLimiting(ModeratoPolicies.StrictRateLimit)
           .Produces<SignUpResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict)
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
           .ProducesProblem(StatusCodes.Status429TooManyRequests);
}
