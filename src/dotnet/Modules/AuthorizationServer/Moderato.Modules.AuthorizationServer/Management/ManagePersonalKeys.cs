using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Moderato.AspNetCore.Identity;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.MultiTenancy.Primitives;
using Moderato.Units.Primitives;

namespace Moderato.Modules.AuthorizationServer.Management;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ManagePersonalKeys(
    IPersonalKeys keys,
    AdminScopes scopes,
    OwnerNames names,
    TimeProvider time,
    UnitsOfKeys units,
    PersonalKeyLimitPolicy limits,
    ConnectedUsers connected,
    ICurrentUser currentUser
)
{
    public async Task<PagedResult<PersonalKeyItem>> ListAsync(
        ManagedReach reach,
        PageRequest page,
        Guid? unit,
        CancellationToken ct)
    {
        var working = new PersonalKeyFilter
        {
            ExpiresAfter = time.GetUtcNow(),
            Unit = unit is { } id ? UnitId.From(id) : null,
        };
        var scope = scopes.PersonalKeysOf(reach);
        var found = (await keys.FindAsync(scope, working, ct)).Select(key => key.SeenIn(scope)).ToList();
        return await ManagementMappings.PageOf(found, page).MapAsync<PersonalKeyInfo, PersonalKeyItem>(
            async shown =>
            {
                var users = await names.UsersAsync(shown.Select(key => key.Owner()), ct);
                var tenants = await names.TenantsAsync(
                    shown.SelectMany(key => key.Tenants).Select(tenant => tenant.ToString()),
                    ct);
                var unitNames = await units.NamesAsync(shown, ct);
                return [.. shown.Select(key => key.ToItem(users, tenants, unitNames))];
            });
    }

    public async Task<PersonalKeyOptionsResponse> OptionsAsync(ClaimsPrincipal session, CancellationToken ct)
    {
        var tenants = TenantIdsOf(session);
        var limit = limits.For(TenantsOf(session));
        return new PersonalKeyOptionsResponse
        {
            PermissionGroups = limit.IsAllowed ? [.. limit.Groups.Order(StringComparer.Ordinal)] : [],
            MaximumLifetimeDays = (int)limit.Longest.TotalDays,
            Units = await units.VisibleAsync(tenants.Count > 0 ? tenants[0] : null, ct),
        };
    }

    // The sign-in scheme and the tenant are those of the session the key is made from.
    public async Task<CreatedPersonalKeyResponse> CreateAsync(
        ClaimsPrincipal session,
        CreatePersonalKeyRequest request,
        CancellationToken ct) =>
        ResponseOf(await keys.CreateAsync(
            User,
            SchemeOf(session),
            new NewPersonalKey(request.Name, request.ExpiresAt, request.PermissionGroups)
            {
                Tenants = TenantIdsOf(session),
                Units = [.. (request.UnitIds ?? []).Select(UnitId.From)],
            },
            ct));

    // Null: the user has no such working key.
    public async Task<CreatedPersonalKeyResponse?> DuplicateAsync(
        Guid personalKeyId,
        DuplicatePersonalKeyRequest request,
        CancellationToken ct) =>
        await keys.DuplicateAsync(User, personalKeyId, request.ExpiresAt, ct) is { } copy ? ResponseOf(copy) : null;

    private AppUserId User => AppUserId.Parse(currentUser.UserId!, null);

    private static string SchemeOf(ClaimsPrincipal session) =>
        session.FindFirst(ConnectedUsers.SchemeClaimType)?.Value
        ?? throw new InvalidOperationException("The session has no sign-in scheme.");

    private string[] TenantsOf(ClaimsPrincipal session) =>
        session.FindFirst(connected.TenantClaimType)?.Value is { Length: > 0 } tenant ? [tenant] : [];

    private IReadOnlyList<TenantId> TenantIdsOf(ClaimsPrincipal session) =>
        [.. TenantsOf(session).Select(tenant => TenantId.Parse(tenant, null))];

    private static CreatedPersonalKeyResponse ResponseOf(CreatedPersonalKey created) => new()
    {
        PersonalKeyId = created.Key.Id,
        Name = created.Key.Name,
        Secret = created.Secret,
        ExpiresAt = created.Key.ExpiresAt,
    };

    // One that was revoked already, or that the caller cannot see, is no error.
    public Task RevokeAsync(ManagedReach reach, Guid personalKeyId, CancellationToken ct) =>
        keys.RevokeSelectedAsync(scopes.PersonalKeysOf(reach), [personalKeyId], ct);
}
