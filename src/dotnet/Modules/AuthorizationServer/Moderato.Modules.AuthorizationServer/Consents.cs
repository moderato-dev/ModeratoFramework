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

        await foreach (var (_, remembered) in AnswersAsync(application, owner, ct))
        {
            if (!remembered.IsOnlyLastChoice
                && asked.All(remembered.Asked.Contains)
                && remembered.Fingerprint == await FingerprintAsync(application, remembered.Asked, ct))
                return [.. asked.Where(remembered.Granted.Contains)];
        }

        return null;
    }

    // Null: the user never answered.
    public async Task<LastChoice?> LastChoiceAsync(object application, ConsentOwner owner, CancellationToken ct)
    {
        await foreach (var (_, last) in AnswersAsync(application, owner, ct))
            return new LastChoice(last.Asked, last.Granted);

        return null;
    }

    // In every tenant. A last choice gives no access, so ending the access of an application starts here.
    public async Task ForgetLastChoicesAsync(string userId, object application, CancellationToken ct)
    {
        var choices = new List<object>();
        await foreach (var (authorization, answer) in AnswersAsync(application, userId, ct))
        {
            if (answer.IsOnlyLastChoice)
                choices.Add(authorization);
        }

        foreach (var authorization in choices)
            await authorizations.TryRevokeAsync(authorization, ct);
    }

    // One tenant: its remembered answer and its last choice, so the application must ask again there.
    public async Task ForgetAsync(string userId, object application, string? tenantId, CancellationToken ct)
    {
        var old = new List<object>();
        await foreach (var (authorization, answer) in AnswersAsync(application, userId, ct))
        {
            if (answer.TenantId == tenantId)
                old.Add(authorization);
        }

        foreach (var authorization in old)
            await authorizations.TryRevokeAsync(authorization, ct);
    }

    public async Task RememberAsync(
        object application,
        ConsentOwner owner,
        IReadOnlyList<string> asked,
        IReadOnlyList<string> granted,
        CancellationToken ct)
    {
        var old = new List<object>();
        await foreach (var (authorization, _) in AnswersAsync(application, owner, ct))
            old.Add(authorization);
        foreach (var authorization in old)
            await authorizations.TryRevokeAsync(authorization, ct);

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
                await FingerprintAsync(application, asked, ct))
            {
                IsOnlyLastChoice = !IsRemembered(owner.TenantId),
            });
        await authorizations.CreateAsync(descriptor, ct);
    }

    // A tenant can only be stricter.
    private bool IsRemembered(string? tenantId) =>
        settings.CurrentValue.Memory == ConsentMemory.RememberUntilChanged
        && (tenantId is null || settings.Get(tenantId).Memory == ConsentMemory.RememberUntilChanged);

    private IAsyncEnumerable<(object Authorization, RememberedConsent Consent)> AnswersAsync(
        object application,
        ConsentOwner owner,
        CancellationToken ct) =>
        AnswersAsync(application, owner.UserId, ct).Where(answer => answer.Consent.TenantId == owner.TenantId);

    private async IAsyncEnumerable<(object Authorization, RememberedConsent Consent)> AnswersAsync(
        object application,
        string userId,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var authorization in authorizations.FindAsync(
            userId,
            await applications.GetIdAsync(application, ct),
            Statuses.Valid,
            AuthorizationTypes.Permanent,
            scopes: null,
            ct))
        {
            if ((await authorizations.GetPropertiesAsync(authorization, ct)).TryGetValue(Property, out var stored)
                && stored.Deserialize<RememberedConsent>() is { } consent)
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
    )
    {
        // Not a consent: it only fills in the next question.
        public bool IsOnlyLastChoice { get; init; }
    }
}

internal sealed record LastChoice(IReadOnlyList<string> Asked, IReadOnlyList<string> Granted);

internal sealed record ConsentOwner(string UserId, string? TenantId);
