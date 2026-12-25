using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

// What a user answered before, per application and tenant: a permanent OpenIddict authorization that no token hangs on,
// so ending one connection does not forget the answer. Ending all of a user's connections does.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class Consents(
    IOpenIddictApplicationManager applications,
    IOpenIddictAuthorizationManager authorizations,
    PermissionGroups groups,
    McpClientAccess access,
    IOptionsMonitor<ConsentSettings> settings,
    TimeProvider time
)
{
    private const string Property = "moderato_consent";

    // Null: ask the user.
    public async Task<IReadOnlyList<string>?> FindAsync(
        object application,
        ConsentOwner owner,
        IReadOnlyList<string> asked,
        CancellationToken ct)
    {
        if (!IsRemembered(owner.TenantId))
            return null;

        await foreach (var (_, remembered) in RememberedAsync(application, owner, ct))
        {
            if (asked.All(remembered.Asked.Contains)
                && remembered.Fingerprint == await FingerprintAsync(application, remembered.Asked, ct))
                return [.. asked.Where(remembered.Granted.Contains)];
        }

        return null;
    }

    public async Task RememberAsync(
        object application,
        ConsentOwner owner,
        IReadOnlyList<string> asked,
        IReadOnlyList<string> granted,
        CancellationToken ct)
    {
        var old = new List<object>();
        await foreach (var (authorization, _) in RememberedAsync(application, owner, ct))
            old.Add(authorization);
        foreach (var authorization in old)
            await authorizations.TryRevokeAsync(authorization, ct);
        if (!IsRemembered(owner.TenantId))
            return;

        var descriptor = new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = await applications.GetIdAsync(application, ct),
            CreationDate = time.GetUtcNow(),
            Status = Statuses.Valid,
            Subject = owner.UserId,
            Type = AuthorizationTypes.Permanent,
        };
        descriptor.Scopes.UnionWith(granted);
        descriptor.Properties[Property] = JsonSerializer.SerializeToElement(
            new RememberedConsent(
                owner.TenantId,
                asked,
                granted,
                await FingerprintAsync(application, asked, ct)));
        await authorizations.CreateAsync(descriptor, ct);
    }

    // A tenant can only be stricter.
    private bool IsRemembered(string? tenantId) =>
        settings.CurrentValue.Memory == ConsentMemory.RememberUntilChanged
        && (tenantId is null || settings.Get(tenantId).Memory == ConsentMemory.RememberUntilChanged);

    private async IAsyncEnumerable<(object Authorization, RememberedConsent Consent)> RememberedAsync(
        object application,
        ConsentOwner owner,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var authorization in authorizations.FindAsync(
            owner.UserId,
            await applications.GetIdAsync(application, ct),
            Statuses.Valid,
            AuthorizationTypes.Permanent,
            scopes: null,
            ct))
        {
            if ((await authorizations.GetPropertiesAsync(authorization, ct)).TryGetValue(Property, out var stored)
                && stored.Deserialize<RememberedConsent>() is { } consent
                && consent.TenantId == owner.TenantId)
                yield return (authorization, consent);
        }
    }

    // What the user saw: the application, and what its permission groups gave.
    private async Task<string> FingerprintAsync(
        object application,
        IReadOnlyList<string> asked,
        CancellationToken ct)
    {
        var clientId = (await applications.GetClientIdAsync(application, ct))!;
        var client = McpClient.In(clientId, await applications.GetPropertiesAsync(application, ct));
        var seen = new
        {
            Name = await applications.GetDisplayNameAsync(application, ct),
            IsVerified = client is null || access.IsVerified(client),
            RedirectUris = (await applications.GetRedirectUrisAsync(application, ct)).Order(StringComparer.Ordinal),
            Groups = asked.Order(StringComparer.Ordinal).Select(
                group => groups.PermissionsOf([group]).Order(StringComparer.Ordinal).Prepend(group)),
        };
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(seen)));
    }

    private sealed record RememberedConsent(
        string? TenantId,
        IReadOnlyList<string> Asked,
        IReadOnlyList<string> Granted,
        string Fingerprint
    );
}

internal sealed record ConsentOwner(string UserId, string? TenantId);
