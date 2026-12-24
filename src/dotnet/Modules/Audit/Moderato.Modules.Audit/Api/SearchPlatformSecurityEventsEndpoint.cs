using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.Modules.Audit.Application;
using Moderato.Modules.Audit.Contracts;

namespace Moderato.Modules.Audit.Api;

internal sealed class SearchPlatformSecurityEventsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/security-events/platform",
            async (
                [FromBody] AuditRecordsQuery query,
                [FromServices] IAuditRecordReadStore records,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(
                    await records.SearchPlatformSecurityAsync(query, cancellationToken).ConfigureAwait(false)))
           .WithName("SearchPlatformSecurityEvents")
           .RequireAuthorization(AuditPermissions.PlatformSecurityRead)
           .SkipTenantResolution();
}
