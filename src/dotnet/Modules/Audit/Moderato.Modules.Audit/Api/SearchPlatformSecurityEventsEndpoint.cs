using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Audit.Application;
using Moderato.Modules.Audit.Contracts.Queries;
using Moderato.Modules.Audit.Contracts;
using Moderato.MultiTenancy.AspNetCore;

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
           .RequirePlatformUser();
}
