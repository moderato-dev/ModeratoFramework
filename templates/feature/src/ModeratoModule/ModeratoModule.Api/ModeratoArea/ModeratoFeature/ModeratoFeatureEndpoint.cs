// Wire-up, then delete this comment:
//   Id: Domain.Shared needs [StronglyTypedId(GuidKind.SqlServerSequential)] public readonly partial record struct ModeratoAggregateId(Guid Value); (once per aggregate; the contracts use it), and the module's Install registers the catalog: uncomment services.AddStronglyTypedValues(ModeratoModuleStronglyTypedValues.Catalog) (using Moderato.StronglyTypedValues).
//   Route: the generated route is the resource route of the area; a second command or query on the same area needs its own (api.md).
//   Module (src/ModeratoModule/ModeratoModule.Module/ModeratoModuleModule.cs):
//     Install:       services.AddScoped<ModeratoFeatureHandler>();
//     MapEndpoints:  app.Map<ModeratoFeatureEndpoint>();            (plus the two usings)
//#if (requiresPermission)
//   Permissions (ModeratoModule.Application.Contracts): add ModeratoFeaturePermissions.Required to ModeratoModulePermissions.All.
//#endif
//#if (isCommand)
//   Translations (ModeratoModule.Domain.Shared/locales/<language>.json, every language of languages.json): "moderato-area.moderato-feature-not-allowed": "<text>".
//#endif
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
//#if (isCommand)
using Moderato.AspNetCore.ProblemDetails;
//#endif
using ModeratoModule.Application.Contracts.ModeratoArea;
using ModeratoModule.Application.ModeratoArea.ModeratoFeature;
//#if (isQuery)
using Moderato.Contracts;
//#endif

namespace ModeratoModule.Api.ModeratoArea.ModeratoFeature;

//#if (isCommand)
/// <summary><c>POST /api/moderato-module/moderato-area</c>: ModeratoFeature (the resource route; an action on one resource is <c>POST /moderato-area/{id}/moderato-feature</c>).</summary>
public sealed class ModeratoFeatureEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/moderato-area", HandleAsync)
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

    private static async Task<IResult> HandleAsync(
        ModeratoFeatureRequest request, ModeratoFeatureHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).Match(
            ok => TypedResults.Ok(ok),
            error => problems.From(error));   // by error kind; override single errors in a switch (results-and-errors.md)
}
//#else
/// <summary><c>GET /api/moderato-module/moderato-area?page=1&amp;pageSize=25</c>: a page of ModeratoFeature.</summary>
public sealed class ModeratoFeatureEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/moderato-area", HandleAsync)
           .WithName("ModeratoFeature")
           .WithSummary("ModeratoFeature.")
//#if (requiresPermission)
           .RequireAuthorization(ModeratoFeaturePermissions.Required)
//#else
           .AllowAnonymous()   // no sign-in (ADR-0036): anyone may call it
//#endif
           .Produces<PagedResult<ModeratoFeatureItem>>()
           .ProducesValidationProblem();

    private static async Task<IResult> HandleAsync(
        [AsParameters] ModeratoFeatureQuery query, ModeratoFeatureHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
}
//#endif
