using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Audit.Application;

namespace Moderato.Modules.Audit.Api;

internal sealed class GetAuditScopeTreeEndpoint : IEndpoint
{
    // MapGet, not MapGetAndHead: records never change through the API, so there is no version for an ETag.
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/scopes/{scopeId:guid}/tree",
            async (
                [FromRoute] Guid scopeId,
                [FromServices] IAuditRecordReadStore records,
                [FromServices] AuditRightsReader rights,
                [FromServices] AuditNames names,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                var granted = await rights.GetAsync(user, cancellationToken).ConfigureAwait(false);
                var tree = await records.GetScopeTreeAsync(scopeId, granted, cancellationToken).ConfigureAwait(false);
                return TypedResults.Ok(tree with
                {
                    Records = await names.AddToAsync(tree.Records, cancellationToken).ConfigureAwait(false),
                });
            })
           .WithName("GetAuditScopeTree")
           .RequireAuditRight();
}
