using Moderato.Modules.AuthorizationServer.Infrastructure.Database;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Contracts;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.AuthorizationServer.Management;

[SuppressMessage("Performance", "CA1812", Justification = "Mapped by its type.")]
internal sealed class TenantAdminEndpoints : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) => AdminEndpoints.Map(
        app,
        ManagedReach.Tenant,
        prefix: "",
        new AdminPermissions(
            AuthorizationServerPermissions.ConnectionsRead,
            AuthorizationServerPermissions.ConnectionsEnd,
            AuthorizationServerPermissions.SettingsManageTenant));
}

// Also the only admin endpoints of an app without tenants.
[SuppressMessage("Performance", "CA1812", Justification = "Mapped by its type.")]
internal sealed class PlatformAdminEndpoints : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) => AdminEndpoints.Map(
        app.MapGroup("/platform").RequirePlatformUser(),
        ManagedReach.Platform,
        prefix: "Platform",
        new AdminPermissions(
            AuthorizationServerPermissions.ConnectionsReadPlatform,
            AuthorizationServerPermissions.ConnectionsEndPlatform,
            AuthorizationServerPermissions.SettingsManagePlatform));
}

internal sealed record AdminPermissions(string Read, string End, string Settings);

internal static class AdminEndpoints
{
    public static void Map(
        IEndpointRouteBuilder app,
        ManagedReach reach,
        string prefix,
        AdminPermissions permissions)
    {
        MapConnections(app, reach, prefix, permissions);
        MapPersonalKeys(app, reach, prefix, permissions);
        MapSettings(app, reach, prefix, permissions);
    }

    private static void MapConnections(
        IEndpointRouteBuilder app,
        ManagedReach reach,
        string prefix,
        AdminPermissions can)
    {
        app.MapGetAndHead("/applications",
            async ([AsParameters] PageRequest page, [FromServices] ManageConnections handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.ApplicationsAsync(reach, page, ct)))
           .WithName($"List{prefix}Applications")
           .WithSummary("Lists the applications, each with its number of connections.")
           .RequireAuthorization(can.Read)
           .Produces<PagedResult<ApplicationItem>>()
           .ProducesValidationProblem();
        app.MapGetAndHead("/connections",
            async ([AsParameters] PageRequest page, [FromQuery] string? clientId,
                   [FromServices] ManageConnections handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.ListAsync(reach, clientId, page, ct)))
           .WithName($"List{prefix}Connections")
           .WithSummary("Lists which application works as which user, newest first; of one application or of all.")
           .RequireAuthorization(can.Read)
           .Produces<PagedResult<ConnectionItem>>()
           .ProducesValidationProblem();
        app.MapDelete("/connections/{connectionId}",
            async ([FromRoute] Guid connectionId, [FromServices] ManageConnections handler, CancellationToken ct) =>
            {
                await handler.EndAsync(reach, connectionId, ct);
                return TypedResults.NoContent();
            })
           .WithName($"End{prefix}Connection")
           .Audited("audit.authorization-server.connection-ended")
           .WithSummary("Ends a connection: the application loses its access at once.")
           .RequireAuthorization(can.End);
        app.MapPost("/connections/end",
            async ([FromBody] EndConnectionsRequest request, [FromServices] ManageConnections handler,
                   CancellationToken ct) =>
                TypedResults.Ok(await handler.EndAllAsync(reach, request, ct)))
           .WithName($"End{prefix}Connections")
           .Audited("audit.authorization-server.connections-ended")
           .WithSummary("Ends every connection of an application, of one user or of all.")
           .RequireAuthorization(can.End)
           .Produces<EndedConnectionsResponse>()
           .ProducesValidationProblem();
    }

    private static void MapPersonalKeys(
        IEndpointRouteBuilder app,
        ManagedReach reach,
        string prefix,
        AdminPermissions can)
    {
        app.MapGetAndHead("/personal-keys",
            async (
                [AsParameters] PageRequest page,
                [FromQuery] Guid? unit,
                [FromServices] ManagePersonalKeys handler,
                CancellationToken ct) =>
                TypedResults.Ok(await handler.ListAsync(reach, page, unit, ct)))
           .WithName($"List{prefix}PersonalKeys")
           .WithSummary("Lists the personal keys that work, newest first, of one unit when asked; never a secret.")
           .RequireAuthorization(can.Read)
           .Produces<PagedResult<PersonalKeyItem>>()
           .ProducesValidationProblem();
        app.MapDelete("/personal-keys/{personalKeyId}",
            async ([FromRoute] Guid personalKeyId, [FromServices] ManagePersonalKeys handler, CancellationToken ct) =>
            {
                await handler.RevokeAsync(reach, personalKeyId, ct);
                return TypedResults.NoContent();
            })
           .WithName($"Revoke{prefix}PersonalKey")
           .Audited("audit.authorization-server.personal-key-revoked")
           .WithSummary("Stops a personal key for good.")
           .RequireAuthorization(can.End);
    }

    private static void MapSettings(
        IEndpointRouteBuilder app,
        ManagedReach reach,
        string prefix,
        AdminPermissions can)
    {
        app.MapGetAndHead("/settings/mcp-clients",
            ([FromServices] ManageMcpClients handler) => TypedResults.Ok(handler.Read()))
           .WithName($"Get{prefix}McpClientSettings")
           .WithSummary("Reads which AI products may connect.")
           .RequireAuthorization(can.Settings)
           .Produces<McpClientSettingsResponse>();
        app.MapPut("/settings/mcp-clients",
            ([FromBody] ChangeMcpClientSettingsRequest request, [FromServices] ManageMcpClients handler,
             CancellationToken ct) =>
                handler.ChangeAsync(reach, request, ct).ToNoContent(error => error switch
                {
                    SettingsErrors.Invalid e => Problems.Validation(e, nameof(request.VerifiedClients)),
                    SettingsErrors.OutsideLimit e => Problems.Validation(e, nameof(request.Policy)),
                    _ => Problems.From(error),
                }))
           .WithName($"Change{prefix}McpClientSettings")
           .WithSummary("Changes which AI products may connect; an empty field follows the level above.")
           .RequireAuthorization(can.Settings)
           .Audited("audit.authorization-server.mcp-clients-changed")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
