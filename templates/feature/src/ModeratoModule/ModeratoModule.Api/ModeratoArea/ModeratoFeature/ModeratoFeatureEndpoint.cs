// Wire-up, then delete this comment:
//   Id: Domain.Shared needs [StronglyTypedId(GuidKind.SqlServerSequential)] public readonly partial record struct ModeratoAggregateId(Guid Value); (once per aggregate; the contracts use it), and the module's Install registers the catalog: uncomment services.AddStronglyTypedIds(ModeratoModuleStronglyTypedIds.Catalog) (using Moderato.Ids).
//   Route: the generated route is the resource route of the area; a second command or query on the same area needs its own (api.md).
//   Module (src/ModeratoModule/ModeratoModule.Module/ModeratoModuleModule.cs):
//     Install:       services.AddScoped<ModeratoFeatureHandler>();
//     MapEndpoints:  app.Map<ModeratoFeatureEndpoint>();            (plus the two usings)
//   Permissions (ModeratoModule.Application.Contracts): add ModeratoFeaturePermissions.Required to ModeratoModulePermissions.All.
//#if (isCommand)
//   Translations (ModeratoModule.Domain.Shared/locales/en.json and nl.json): "moderato-area.moderato-feature-not-allowed": "<text>".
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
//#if (isCommand)
using ModeratoModule.Domain.Shared.ModeratoArea;
//#endif

namespace ModeratoModule.Api.ModeratoArea.ModeratoFeature;

//#if (isCommand)
/// <summary><c>POST /moderato-module/moderato-area</c>: ModeratoFeature (the resource route; an action on one resource is <c>POST /moderato-area/{id}/moderato-feature</c>).</summary>
public sealed class ModeratoFeatureEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/moderato-area", HandleAsync)
           .WithName("ModeratoFeature")
           .WithSummary("ModeratoFeature.")
           .RequireAuthorization(ModeratoFeaturePermissions.Required)
           .Produces<ModeratoFeatureResponse>()
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        ModeratoFeatureRequest request, ModeratoFeatureHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).Match(
            ok => TypedResults.Ok(ok),
            error => error switch   // exhaustive: an unmapped error is a build error
            {
                ModeratoFeatureNotAllowedError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
            });
}
//#else
/// <summary><c>GET /moderato-module/moderato-area?page=1&amp;pageSize=25</c>: a page of ModeratoFeature.</summary>
public sealed class ModeratoFeatureEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/moderato-area", HandleAsync)
           .WithName("ModeratoFeature")
           .WithSummary("ModeratoFeature.")
           .RequireAuthorization(ModeratoFeaturePermissions.Required)
           .Produces<PagedResult<ModeratoFeatureItem>>()
           .ProducesValidationProblem();

    private static async Task<IResult> HandleAsync(
        [AsParameters] ModeratoFeatureQuery query, ModeratoFeatureHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(query, cancellationToken));
}
//#endif
