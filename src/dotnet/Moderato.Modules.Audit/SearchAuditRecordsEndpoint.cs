using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;
using Moderato.Modules.Audit.Contracts;

namespace Moderato.Modules.Audit;

/// <summary><c>QUERY /api/moderato/audit/records</c>: search the caller's tenant's audit records (permission <c>audit.records.read</c>).</summary>
internal sealed class SearchAuditRecordsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/records", HandleAsync)
           .WithName("SearchAuditRecords")
           .RequireAuthorization(AuditPermissions.RecordsRead);

    private static async Task<Ok<PagedResult<AuditRecordItem>>> HandleAsync(
        AuditRecordsQuery query, AuditRecordSearch search, CancellationToken cancellationToken) =>
        TypedResults.Ok(await search.SearchAsync(query, cancellationToken).ConfigureAwait(false));
}
