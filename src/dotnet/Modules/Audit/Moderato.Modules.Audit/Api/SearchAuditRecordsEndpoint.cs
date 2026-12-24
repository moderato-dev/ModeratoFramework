using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Audit.Application;
using Moderato.Modules.Audit.Contracts;
using Moderato.Modules.Audit.Infrastructure;

namespace Moderato.Modules.Audit.Api;

internal sealed class SearchAuditRecordsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var modules = app.ServiceProvider.GetRequiredService<AuditModuleBuilder>().Modules;
        app.MapQuery("/records",
            async (
                [FromBody] AuditRecordsQuery query,
                [FromServices] IAuditRecordReadStore records,
                [FromServices] IOptions<PermissionOptions> permissions,
                HttpContext context,
                CancellationToken cancellationToken) =>
            {
                var granted = context.User.FindAll(permissions.Value.ClaimType)
                    .Select(claim => claim.Value)
                    .ToHashSet(StringComparer.Ordinal);
                return TypedResults.Ok(
                    await records.SearchAsync(query, AuditRights.Of(granted, modules), cancellationToken)
                        .ConfigureAwait(false));
            })
           .WithName("SearchAuditRecords")
           .RequireAnyPermission([.. AuditRights.Permissions(modules)]);
    }
}
