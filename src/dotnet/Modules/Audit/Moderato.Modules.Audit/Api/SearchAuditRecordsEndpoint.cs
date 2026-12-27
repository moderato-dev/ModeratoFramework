using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;
using Moderato.Modules.Audit.Application;
using Moderato.Modules.Audit.Contracts.Queries;

namespace Moderato.Modules.Audit.Api;

internal sealed class SearchAuditRecordsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/records",
            async (
                [FromBody] AuditRecordsQuery query,
                [FromServices] IAuditRecordReadStore records,
                [FromServices] AuditRightsReader rights,
                [FromServices] AuditNames names,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                var granted = await rights.GetAsync(user, cancellationToken).ConfigureAwait(false);
                var page = await records.SearchAsync(query, granted, cancellationToken).ConfigureAwait(false);
                var items = await names.AddToAsync(page.Items, cancellationToken).ConfigureAwait(false);
                return TypedResults.Ok(PagedResult.Create(items, query, page.TotalItems));
            })
           .WithName("SearchAuditRecords")
           .RequireAuditRight();
}
