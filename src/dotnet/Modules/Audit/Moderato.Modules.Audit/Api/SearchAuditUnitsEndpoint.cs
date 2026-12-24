using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Audit.Application;

namespace Moderato.Modules.Audit.Api;

internal sealed class SearchAuditUnitsEndpoint : IEndpoint
{
    // MapGet, not MapGetAndHead: a list to choose from has no version for an ETag.
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/units",
            async (
                [FromQuery] string? search,
                [FromServices] AuditRightsReader rights,
                [FromServices] AuditNames names,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await names.SearchUnitsAsync(
                    await rights.GetAsync(user, cancellationToken).ConfigureAwait(false),
                    search?.Trim() ?? "",
                    cancellationToken).ConfigureAwait(false)))
           .WithName("SearchAuditUnits")
           .RequireAuditRight();
}
