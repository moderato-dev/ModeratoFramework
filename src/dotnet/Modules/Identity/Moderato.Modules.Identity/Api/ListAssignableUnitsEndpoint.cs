using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class ListAssignableUnitsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/roles/{role}/units",
            ([FromRoute] string role, [FromQuery] string? search, [FromServices] RoleChoices handler,
             CancellationToken cancellationToken) =>
                handler.GetUnitsAsync(role, search, cancellationToken).ToResult(ok => TypedResults.Ok(ok)))
           .WithName("ListAssignableUnits")
           .WithSummary("Lists the units on which the caller may give a role: the first 20 whose name matches.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.RoleAssignmentsAssign)
           .Produces<AssignableUnitsResponse>()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
