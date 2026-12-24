using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Audit.Application;

namespace Moderato.Modules.Audit.Api;

internal sealed class GetAuditScopeTreeEndpoint : IEndpoint
{
    // MapGet, not MapGetAndHead: records never change through the API, so there is no version for an ETag.
    public static void Map(IEndpointRouteBuilder app)
    {
        var modules = app.ServiceProvider.GetRequiredService<AuditedModules>().Names;
        app.MapGet("/scopes/{scopeId:guid}/tree",
            async (
                [FromRoute] Guid scopeId,
                [FromServices] IAuditRecordReadStore records,
                HttpContext context,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(
                    await records.GetScopeTreeAsync(scopeId, context.AuditRights(modules), cancellationToken)
                        .ConfigureAwait(false)))
           .WithName("GetAuditScopeTree")
           .RequireAnyPermission([.. AuditRights.Permissions(modules)]);
    }
}
