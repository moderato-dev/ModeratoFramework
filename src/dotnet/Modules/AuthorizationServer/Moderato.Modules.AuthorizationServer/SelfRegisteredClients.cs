using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

// MCP clients nobody registered by hand: one application per product (its metadata document) or per registration.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class SelfRegisteredClients(
    IServiceScopeFactory scopes,
    Applications applications,
    PermissionGroups groups,
    ClientMetadataDocuments documents,
    McpClientAccess access,
    SelfRegistrationLimiter limiter,
    IOptions<AuthorizationServerOptions> options,
    TimeProvider time
)
{
    // The answer to the client when it may not go on; null: it is registered.
    public async Task<(string Error, string Description)?> EnsureAsync(
        string clientId,
        HttpContext http,
        CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        SelfRegistration? registration = null;
        if (await manager.FindByClientIdAsync(clientId, ct) is { } stored)
        {
            registration = SelfRegistration.In(await manager.GetPropertiesAsync(stored, ct));
            if (registration is null)
                return null;
        }

        var client = new McpClient(clientId, ClientSource.MetadataDocument);
        if (!access.IsAllowed(client, tenantId: null))
            return (Errors.UnauthorizedClient, "The app does not allow this client.");

        var now = time.GetUtcNow();
        if (registration?.ReadAgainAt > now)
            return null;

        if (clientId.Length > Applications.ClientIdMaxLength || !ClientMetadataDocuments.IsAddress(clientId))
        {
            return (
                Errors.InvalidClient,
                $"A client ID that is an address is https, has a path and at most {Applications.ClientIdMaxLength} "
                + "characters.");
        }

        if (!access.IsVerified(client) && !limiter.TryAcquire(http, out _))
            return (Errors.TemporarilyUnavailable, "Too many new clients from this address; try again later.");

        if (await documents.ReadAsync(clientId, ct) is not var (metadata, useFor))
            return (Errors.InvalidClient, "The metadata document of the client cannot be used.");

        await SaveAsync(
            clientId,
            metadata,
            new SelfRegistration(ClientSource.MetadataDocument, registration?.RegisteredAt ?? now, now + useFor),
            ct);
        return null;
    }

    public async Task<(string ClientId, DateTimeOffset RegisteredAt)> RegisterAsync(
        ClientMetadata metadata,
        CancellationToken ct)
    {
        var clientId = $"mcp-{Guid.NewGuid():N}";
        var now = time.GetUtcNow();
        await SaveAsync(clientId, metadata, new SelfRegistration(ClientSource.Registration, now, null), ct);
        return (clientId, now);
    }

    public async Task RemoveUnusedAsync(CancellationToken ct)
    {
        var registeredBefore = time.GetUtcNow() - options.Value.SelfRegistration.RemoveUnusedAfter;
        foreach (var clientId in await UnusedAsync(registeredBefore, ct))
            await applications.RemoveAsync(clientId, ct);
    }

    private async Task<List<string>> UnusedAsync(DateTimeOffset registeredBefore, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var authorizations = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
        var old = new List<(string Id, string ClientId, ClientSource Source)>();
        await foreach (var stored in manager.ListAsync(cancellationToken: ct))
        {
            if (SelfRegistration.In(await manager.GetPropertiesAsync(stored, ct)) is { } registration
                && registration.RegisteredAt < registeredBefore)
            {
                var id = await manager.GetIdAsync(stored, ct);
                var clientId = await manager.GetClientIdAsync(stored, ct);
                old.Add((id!, clientId!, registration.Source));
            }
        }

        var unused = new List<string>();
        foreach (var (id, clientId, source) in old)
        {
            var isUsed = false;
            await foreach (var authorization in authorizations.FindByApplicationIdAsync(id, ct))
            {
                // A product comes back under the same client ID, so a remembered consent keeps it; one that posted its
                // registration gets a new ID each time.
                isUsed |= source == ClientSource.MetadataDocument
                    || !await authorizations.HasTypeAsync(authorization, AuthorizationTypes.Permanent, ct);
            }

            if (!isUsed)
                unused.Add(clientId);
        }

        return unused;
    }

    private Task SaveAsync(
        string clientId,
        ClientMetadata metadata,
        SelfRegistration registration,
        CancellationToken ct) => applications.SaveAsync(
            clientId,
            descriptor =>
            {
                descriptor.DisplayName = metadata.Name;
                descriptor.ConsentType = ConsentTypes.Explicit;
                // Native: OpenIddict then accepts every port on localhost (RFC 8252).
                descriptor.ApplicationType = metadata.IsNative ? ApplicationTypes.Native : ApplicationTypes.Web;
                descriptor.RedirectUris.Clear();
                descriptor.RedirectUris.UnionWith(metadata.RedirectUris);
                ApplicationKinds.Set(descriptor.Properties, ApplicationKind.McpClient);
                registration.AddTo(descriptor.Properties);
                Applications.SetPermissions(descriptor, groups.Names);
            },
            ct);
}
