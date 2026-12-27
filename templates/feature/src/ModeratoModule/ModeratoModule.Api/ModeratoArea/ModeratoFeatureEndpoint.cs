// Wire-up, then delete this comment:
//   Id: Domain.Shared needs [StronglyTypedId(GuidKind.SqlServerSequential)] public readonly partial record struct
// ModeratoAggregateId(Guid Value); (once per aggregate; the contracts use it), and the module's Install registers the
// catalog: uncomment services.AddStronglyTypedValues(ModeratoModuleStronglyTypedValues.Catalog) (using
// Moderato.StronglyTypedValues).
//   Route: the generated route is the resource route of the area; a second feature of the same kind on the area
// needs its own (api.md).
//   Module (src/ModeratoModule/ModeratoModule.Module/ModeratoModuleModule.cs):
//     Install:       services.AddScoped<ModeratoFeatureHandler>();
//     MapEndpoints:  app.Map<ModeratoFeatureEndpoint>();            (plus the two usings)
//#if (requiresPermission)
//   Permissions (ModeratoModule.Application.Contracts): add ModeratoFeaturePermissions.Required to
// ModeratoModulePermissions.All, one entry per line.
//#endif
//#if (isCommand)
//   Translations (Domain.Shared/locales, every language): "moderato-area.moderato-feature-not-allowed": "<text>",
// "audit.moderato-area.moderato-feature": "<what was done>".
//#endif
//#if (isGet)
//   Translations (Domain.Shared/locales, every language): "moderato-area.not-found": "<text>".
//   ModeratoAggregateErrors already has a NotFound? Delete the generated ModeratoAggregateErrors.NotFound.cs.
//#endif
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
//#if (isCommand)
using Moderato.Auditing.AspNetCore;
//#endif
using Moderato.AspNetCore.Endpoints;
//#if (isGet)
using Moderato.AspNetCore.ETags;
//#endif
//#if (isCommand || isGet)
using Moderato.AspNetCore.ProblemDetails;
//#endif
//#if (requiresPermission)
using ModeratoModule.Application.Contracts.ModeratoArea;
//#endif
//#if (isPage)
using ModeratoModule.Application.Contracts.ModeratoArea.Queries;
//#endif
//#if (isCommand)
using ModeratoModule.Application.Contracts.ModeratoArea.Requests;
//#endif
using ModeratoModule.Application.Contracts.ModeratoArea.Responses;
using ModeratoModule.Application.ModeratoArea;
//#if (isGet)
using ModeratoModule.Domain.Shared;
//#endif
//#if (isPage)
using Moderato.Contracts;
//#endif

namespace ModeratoModule.Api.ModeratoArea;

//#if (isCommand)
public sealed class ModeratoFeatureEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/moderato-area",
            (
                [FromBody] ModeratoFeatureRequest request,
                [FromServices] ModeratoFeatureHandler handler,
                CancellationToken cancellationToken) =>
                // errors by kind; overrides: results-and-errors.md
                handler.HandleAsync(request, cancellationToken).ToOk())
           .WithName("ModeratoFeature")
           .WithSummary("ModeratoFeature.")
//#if (requiresPermission)
           .RequireAuthorization(ModeratoFeaturePermissions.Required)
//#else
           .AllowAnonymous()   // no sign-in (ADR-0036): anyone may call it
//#endif
           .Audited("audit.moderato-area.moderato-feature")
           .Produces<ModeratoFeatureResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
//#elseif (isGet)
public sealed class ModeratoFeatureEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/moderato-area/{moderatoAggregateId}",
            (
                [FromRoute] ModeratoAggregateId moderatoAggregateId,
                [FromServices] ModeratoFeatureHandler handler,
                HttpContext context,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(new ModeratoFeatureQuery(moderatoAggregateId), cancellationToken).ToResult(
                    ok => TypedResults.Ok(ok).WithETag(ok.Version, context)))
           .WithName("ModeratoFeature")
           .WithSummary("ModeratoFeature.")
//#if (requiresPermission)
           .RequireAuthorization(ModeratoFeaturePermissions.Required)
//#else
           .AllowAnonymous()   // no sign-in (ADR-0036): anyone may call it
//#endif
           .Produces<ModeratoFeatureResponse>()
           .ProducesETag()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
//#else
public sealed class ModeratoFeatureEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
//#if (isLookup)
        app.MapQuery("/moderato-area",
//#else
        app.MapGet("/moderato-area",
//#endif
            async (
//#if (isLookup)
                [FromBody] ModeratoFeatureQuery query,
//#else
                [AsParameters] ModeratoFeatureQuery query,
//#endif
                [FromServices] ModeratoFeatureHandler handler,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)))
           .WithName("ModeratoFeature")
           .WithSummary("ModeratoFeature.")
//#if (requiresPermission)
           .RequireAuthorization(ModeratoFeaturePermissions.Required)
//#else
           .AllowAnonymous()   // no sign-in (ADR-0036): anyone may call it
//#endif
           .Produces<PagedResult<ModeratoFeatureItem>>()
           .ProducesValidationProblem();
}
//#endif
