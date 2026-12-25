using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.Contracts;

namespace Moderato.Modules.AuthorizationServer.Management;

// What the signed-in user gave access to. Every tenant: a connection in another one is theirs too.
[SuppressMessage("Performance", "CA1812", Justification = "Mapped by its type.")]
internal sealed class AccountEndpoints : IEndpoint
{
    private const ManagedReach Reach = ManagedReach.OwnAccount;

    public static void Map(IEndpointRouteBuilder app)
    {
        var account = app.MapGroup("/account").SkipTenantResolution();
        account.RequireAuthorization();
        account.MapGetAndHead("/connections",
            async ([AsParameters] PageRequest page, [FromServices] ManageConnections handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.ListAsync(Reach, clientId: null, page, ct)))
               .WithName("ListOwnConnections")
               .WithSummary("Lists the applications that work as the signed-in user, newest first.")
               .Produces<PagedResult<ConnectionItem>>()
               .ProducesValidationProblem();
        account.MapDelete("/connections/{connectionId}",
            async ([FromRoute] Guid connectionId, [FromServices] ManageConnections handler, CancellationToken ct) =>
            {
                await handler.EndAsync(Reach, connectionId, ct);
                return TypedResults.NoContent();
            })
               .WithName("EndOwnConnection")
               .Audited("audit.authorization-server.connection-ended")
               .WithSummary("Ends an own connection: the application loses its access at once.");
        account.MapGetAndHead("/personal-keys",
            async ([AsParameters] PageRequest page, [FromServices] ManagePersonalKeys handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.ListAsync(Reach, page, unit: null, ct)))
               .WithName("ListOwnPersonalKeys")
               .WithSummary("Lists the own personal keys that work, newest first; never a secret.")
               .Produces<PagedResult<PersonalKeyItem>>()
               .ProducesValidationProblem();
        account.MapDelete("/personal-keys/{personalKeyId}",
            async ([FromRoute] Guid personalKeyId, [FromServices] ManagePersonalKeys handler, CancellationToken ct) =>
            {
                await handler.RevokeAsync(Reach, personalKeyId, ct);
                return TypedResults.NoContent();
            })
               .WithName("RevokeOwnPersonalKey")
               .Audited("audit.authorization-server.personal-key-revoked")
               .WithSummary("Stops an own personal key for good.");
    }
}
