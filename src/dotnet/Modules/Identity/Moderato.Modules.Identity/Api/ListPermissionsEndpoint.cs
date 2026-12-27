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

internal sealed class ListPermissionsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/roles/permissions",
            ([FromServices] ReadRoles handler) => TypedResults.Ok(handler.ListPermissions()))
           .WithName("ListPermissions")
           .WithSummary("Lists the permissions a role can have.")
           .RequireAuthorization(IdentityPermissions.RolesRead)
           .Produces<PermissionListResponse>();
}
