using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Audit.Contracts;

namespace Moderato.Modules.Audit;

/// <summary>
/// <c>QUERY /api/moderato/audit/records</c>: search the caller's tenant's audit records (permission
/// <c>audit.records.read</c>).
/// </summary>
internal sealed class SearchAuditRecordsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/records",
            async (
                [FromBody] AuditRecordsQuery query,
                [FromServices] AuditRecordSearch search,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await search.SearchAsync(query, cancellationToken).ConfigureAwait(false)))
           .WithName("SearchAuditRecords")
           .RequireAuthorization(AuditPermissions.RecordsRead);
}
