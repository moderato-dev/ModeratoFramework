using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Audit.Application;
using Moderato.Modules.Audit.Contracts;

namespace Moderato.Modules.Audit.Api;

internal sealed class SearchAuditRecordsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/records",
            async (
                [FromBody] AuditRecordsQuery query,
                [FromServices] IAuditRecordReadStore records,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await records.SearchAsync(query, cancellationToken).ConfigureAwait(false)))
           .WithName("SearchAuditRecords")
           .RequireAuthorization(AuditPermissions.RecordsRead);
}
