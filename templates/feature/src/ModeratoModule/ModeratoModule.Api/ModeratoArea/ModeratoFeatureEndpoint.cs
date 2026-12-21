// Wire-up, then delete this comment:
//   Id: Domain.Shared needs [StronglyTypedId(GuidKind.SqlServerSequential)] public readonly partial record struct
// ModeratoAggregateId(Guid Value); (once per aggregate; the contracts use it), and the module's Install registers the
// catalog: uncomment services.AddStronglyTypedValues(ModeratoModuleStronglyTypedValues.Catalog) (using
// Moderato.StronglyTypedValues).
//   Route: the generated route is the resource route of the area; a second command or query on the same area needs its
// own (api.md).
//   Module (src/ModeratoModule/ModeratoModule.Module/ModeratoModuleModule.cs):
//     Install:       services.AddScoped<ModeratoFeatureHandler>();
//     MapEndpoints:  app.Map<ModeratoFeatureEndpoint>();            (plus the two usings)
//#if (requiresPermission)
//   Permissions (ModeratoModule.Application.Contracts): add ModeratoFeaturePermissions.Required to
// ModeratoModulePermissions.All, one entry per line.
//#endif
//#if (isCommand)
//   Translations (ModeratoModule.Domain.Shared/locales/<language>.json, every language of languages.json):
// "moderato-area.moderato-feature-not-allowed": "<text>".
//#endif
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
//#if (isCommand)
using Moderato.AspNetCore.ProblemDetails;
//#endif
using ModeratoModule.Application.Contracts.ModeratoArea;
using ModeratoModule.Application.ModeratoArea;
//#if (isQuery)
using Moderato.Contracts;
//#endif

namespace ModeratoModule.Api.ModeratoArea;

//#if (isCommand)
/// <summary>
/// <c>POST /api/moderato-module/moderato-area</c>: ModeratoFeature (the resource route; an action on one resource is
/// <c>POST /moderato-area/{id}/moderato-feature</c>).
/// </summary>
public sealed class ModeratoFeatureEndpoint : IEndpoint
{
    /// <inheritdoc />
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
           .Produces<ModeratoFeatureResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
//#else
/// <summary><c>GET /api/moderato-module/moderato-area?page=1&amp;pageSize=25</c>: a page of ModeratoFeature.</summary>
public sealed class ModeratoFeatureEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/moderato-area",
            async (
                [AsParameters] ModeratoFeatureQuery query,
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
