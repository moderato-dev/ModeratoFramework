using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Audit.Application;
using Moderato.Modules.Audit.Contracts;

namespace Moderato.Modules.Audit.Api;

internal sealed class SearchAuditRecordsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var modules = app.ServiceProvider.GetRequiredService<AuditedModules>().Names;
        app.MapQuery("/records",
            async (
                [FromBody] AuditRecordsQuery query,
                [FromServices] IAuditRecordReadStore records,
                HttpContext context,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(
                    await records.SearchAsync(query, context.AuditRights(modules), cancellationToken)
                        .ConfigureAwait(false)))
           .WithName("SearchAuditRecords")
           .RequireAnyPermission([.. AuditRights.Permissions(modules)]);
    }
}
