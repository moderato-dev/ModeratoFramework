using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class ListRolesEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/roles",
            async ([FromServices] ReadRoles handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.ListAsync(cancellationToken)))
           .WithName("ListRoles")
           .WithSummary("Lists the roles: static ones and own ones.")
           .RequireAuthorization(IdentityPermissions.RolesRead)
           .Produces<RoleListResponse>();
}
