using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Queries;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Api;

internal sealed class SearchUsersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/users",
            async ([FromBody] UsersQuery query, [FromServices] ReadUsers users, CancellationToken cancellationToken) =>
                TypedResults.Ok(await users.SearchAsync(query, cancellationToken)))
           .WithName("SearchUsers")
           .WithSummary("Lists the users of the tenant, or of the units the caller manages.")
           .RequirePermissionOnAnyLevel(IdentityPermissions.UsersRead)
           .ProducesValidationProblem();
}
