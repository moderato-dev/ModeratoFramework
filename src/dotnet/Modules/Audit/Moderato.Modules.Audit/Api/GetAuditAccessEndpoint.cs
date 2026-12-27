using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Audit.Application;
using Moderato.Modules.Audit.Contracts.Responses;

namespace Moderato.Modules.Audit.Api;

internal sealed class GetAuditAccessEndpoint : IEndpoint
{
    // For the navigation: every signed-in user may ask, and nothing to see is an answer.
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/access",
            async (
                [FromServices] AuditRightsReader rights,
                [FromServices] AuditNames names,
                ClaimsPrincipal user,
                CancellationToken cancellationToken) =>
            {
                var granted = await rights.GetAsync(user, cancellationToken).ConfigureAwait(false);
                return TypedResults.Ok(new AuditAccess
                {
                    Modules =
                    [
                        .. granted.Granted.Select(right => right.Module).Distinct().Order(StringComparer.Ordinal),
                    ],
                    HasUnits = !granted.IsNone && await names.HasUnitsAsync(cancellationToken).ConfigureAwait(false),
                    HasUserNames = names.HasUsers && granted.IsForWholeTenant,
                });
            })
           .WithName("GetAuditAccess")
           .RequireAuthorization();
}
