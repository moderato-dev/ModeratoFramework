using Moderato.Modules.AuthorizationServer;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.AuthorizationServer.Infrastructure.Database;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class PersonalKeys(
    AuthorizationServerDbContext database,
    PermissionGroups groups,
    PersonalKeyLimitPolicy limits,
    TimeProvider time,
    IServiceProvider services
) : IPersonalKeys
{

    // A recognisable start for secret scanners, then the key ID and the secret.
    public const string SecretPrefix = "mod_pk_";

    private const int IdLength = 32;
    private const int SecretBytes = 32;
    private const int ShownPrefixLength = 7 + 8;

    public static string ClientIdOf(Guid id) => $"personal-key:{id:N}";

    // The ID and the hash of the secret; null: not a key of this form.
    public static (Guid Id, byte[] Hash)? Parse(string token)
    {
        if (!token.StartsWith(SecretPrefix, StringComparison.Ordinal)
            || token.Length <= SecretPrefix.Length + IdLength
            || !Guid.TryParseExact(token.AsSpan(SecretPrefix.Length, IdLength), "N", out var id))
            return null;

        return (id, SHA256.HashData(Encoding.ASCII.GetBytes(token[(SecretPrefix.Length + IdLength)..])));
    }

    public async Task<CreatedPersonalKey> CreateAsync(
        AppUserId user,
        string scheme,
        NewPersonalKey key,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(scheme);
        if (string.IsNullOrWhiteSpace(key.Name) || key.Name.Length > PersonalKeyRow.NameMaxLength)
            throw Invalid($"Name the key, with at most {PersonalKeyRow.NameMaxLength} characters.", nameof(key));

        string[] chosen = [.. key.PermissionGroups.Distinct(StringComparer.Ordinal)];
        if (chosen.Length == 0)
            throw Invalid("Choose at least one permission group.", nameof(key));

        string[] tenants =
        [
            .. (key.Tenants.Count > 0
                ? key.Tenants
                : services.GetService<ITenantContext>()?.TenantId is { } current ? [current] : [])
                .Select(tenant => tenant.ToString()).Distinct(StringComparer.OrdinalIgnoreCase),
        ];
        var limit = limits.For(tenants);
        if (!limit.IsAllowed)
            throw Invalid("Personal keys are switched off here.", nameof(key));

        if (key.Units.Any(unit => unit == default))
            throw Invalid("A unit of the key must not be the default unit ID.", nameof(key));

        if (key.Units.Count > 0 && !PersonalKeyUnits.AreRegistered(services))
            throw Invalid("This app has no units: a key cannot be limited to units.", nameof(key));

        CheckExpiry(key.ExpiresAt, limit.Longest);
        if (chosen.FirstOrDefault(group => !limit.Groups.Contains(group) || !groups.Names.Contains(group)) is { } no)
            throw Invalid($"A personal key cannot have the permission group '{no}'.", nameof(key));

        var row = new PersonalKeyRow
        {
            Id = Guid.CreateVersion7(),
            UserId = user.ToString(),
            Scheme = scheme,
            Name = key.Name.Trim(),
            Groups = string.Join(' ', chosen),
            Tenants = string.Join(' ', tenants),
            Units = string.Join(' ', key.Units.Distinct().Select(unit => unit.Value.ToString("D"))),
            CreatedAt = time.GetUtcNow(),
            ExpiresAt = key.ExpiresAt,
        };
        var secret = NewSecret(row);
        database.PersonalKeys.Add(row);
        await database.SaveChangesAsync(ct);
        await RecordAsync(SecurityEventKeys.KeyCreated, row, ct);
        return new CreatedPersonalKey(InfoOf(row), secret);
    }

    public async Task<IReadOnlyList<PersonalKeyInfo>> ListAsync(AppUserId user, CancellationToken ct)
    {
        var id = user.ToString();
        var rows = await database.PersonalKeys.AsNoTracking().Where(row => row.UserId == id).ToListAsync(ct);
        return [.. rows
            .OrderBy(row => row.RevokedAt is not null)
            .ThenByDescending(row => row.CreatedAt)
            .Select(InfoOf)];
    }

    public async Task<CreatedPersonalKey?> DuplicateAsync(
        AppUserId user,
        Guid id,
        DateTimeOffset expiresAt,
        CancellationToken ct)
    {
        if (await FindAsync(user, id, ct) is not { RevokedAt: null } row)
            return null;

        var copy = new NewPersonalKey(row.Name, expiresAt, row.GroupNames)
        {
            Tenants = [.. row.TenantIds.Select(tenant => TenantId.Parse(tenant, CultureInfo.InvariantCulture))],
            Units = row.UnitIds,
        };
        return await CreateAsync(user, row.Scheme, copy, ct);
    }

    public async Task<bool> RevokeAsync(AppUserId user, Guid id, CancellationToken ct)
    {
        if (await FindAsync(user, id, ct) is not { RevokedAt: null } row)
            return false;

        row.RevokedAt = time.GetUtcNow();
        await database.SaveChangesAsync(ct);
        await RecordAsync(SecurityEventKeys.KeyRevoked, row, ct);
        return true;
    }

    public async Task<IReadOnlyList<PersonalKeyInfo>> FindAsync(
        PersonalKeyScope scope,
        PersonalKeyFilter filter,
        CancellationToken ct) =>
        [.. (await MatchingAsync(scope, filter, isTracked: false, ct)).Select(InfoOf)];

    public async Task<int> CountAsync(PersonalKeyScope scope, PersonalKeyFilter filter, CancellationToken ct) =>
        (await MatchingAsync(scope, filter, isTracked: false, ct)).Count;

    public async Task<int> RevokeMatchingAsync(
        PersonalKeyScope scope,
        PersonalKeyFilter filter,
        CancellationToken ct)
    {
        var rows = await MatchingAsync(scope, filter, isTracked: true, ct);
        return await RevokeRowsAsync([.. rows.Where(row => row.RevokedAt is null)], ct);
    }

    public async Task<int> RevokeSelectedAsync(
        PersonalKeyScope scope,
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var all = new PersonalKeyFilter { IsRevokedIncluded = true };
        var rows = await MatchingAsync(scope, all, isTracked: true, ct);
        return await RevokeRowsAsync([.. rows.Where(row => row.RevokedAt is null && ids.Contains(row.Id))], ct);
    }

    private async Task<int> RevokeRowsAsync(List<PersonalKeyRow> rows, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        foreach (var row in rows)
            row.RevokedAt = now;

        await database.SaveChangesAsync(ct);
        foreach (var row in rows)
            await RecordAsync(SecurityEventKeys.KeyRevoked, row, ct);

        return rows.Count;
    }

    // Never more than the scope shows: the SQL part first, then the tenant and the rights in memory.
    private async Task<List<PersonalKeyRow>> MatchingAsync(
        PersonalKeyScope scope,
        PersonalKeyFilter filter,
        bool isTracked,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(filter);
        var query = isTracked ? database.PersonalKeys.AsQueryable() : database.PersonalKeys.AsNoTracking();
        if (scope.User is { } own)
        {
            var owner = own.ToString();
            query = query.Where(row => row.UserId == owner);
        }

        if (filter.User is { } wanted)
        {
            var id = wanted.ToString();
            query = query.Where(row => row.UserId == id);
        }

        if (!filter.IsRevokedIncluded)
            query = query.Where(row => row.RevokedAt == null);

        if (filter.ExpiresBefore is { } before)
            query = query.Where(row => row.ExpiresAt < before);

        if (filter.ExpiresAfter is { } after)
            query = query.Where(row => row.ExpiresAt > after);

        if (filter.NotUsedSince is { } since)
            query = query.Where(row => row.LastUsedAt == null || row.LastUsedAt < since);

        var rows = await query.OrderByDescending(row => row.CreatedAt).ToListAsync(ct);
        return
        [
            .. rows.Where(row =>
                IsIn(row, scope.Tenant)
                && (filter.Unit is not { } unit || row.UnitIds.Contains(unit))
                && IsIn(row, filter.Tenant)
                && (filter.PermissionGroup is not { } group || row.GroupNames.Contains(group, StringComparer.Ordinal))),
        ];
    }

    private static bool IsIn(PersonalKeyRow row, TenantId? tenant) =>
        tenant is not { } id || row.TenantIds.Contains(id.ToString(), StringComparer.OrdinalIgnoreCase);

    private static RefusedPersonalKeyException Invalid(string reason, string parameter) => new(reason, parameter);

    private static PersonalKeyInfo InfoOf(PersonalKeyRow row) => new(
        row.Id,
        row.Name,
        row.Prefix,
        row.GroupNames,
        [.. row.TenantIds.Select(tenant => TenantId.Parse(tenant, CultureInfo.InvariantCulture))],
        row.CreatedAt,
        row.ExpiresAt,
        row.RevokedAt)
    {
        UserId = row.UserId,
        Units = row.UnitIds,
        LastUsedAt = row.LastUsedAt,
    };

    private static string NewSecret(PersonalKeyRow row)
    {
        var secret = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(SecretBytes));
        row.SecretHash = SHA256.HashData(Encoding.ASCII.GetBytes(secret));
        var text = $"{SecretPrefix}{row.Id:N}{secret}";
        row.Prefix = text[..ShownPrefixLength];
        return text;
    }

    private void CheckExpiry(DateTimeOffset expiresAt, TimeSpan longest)
    {
        var now = time.GetUtcNow();
        if (expiresAt <= now)
            throw Invalid("The expiry must be in the future.", nameof(expiresAt));

        if (expiresAt - now > longest)
            throw Invalid($"A key lives at most {longest.TotalDays:0.#} days.", nameof(expiresAt));
    }

    private async Task<PersonalKeyRow?> FindAsync(AppUserId user, Guid id, CancellationToken ct)
    {
        var owner = user.ToString();
        return await database.PersonalKeys.FirstOrDefaultAsync(row => row.Id == id && row.UserId == owner, ct);
    }

    private Task RecordAsync(string key, PersonalKeyRow row, CancellationToken ct) =>
        services.GetService<ISecurityEventRecorder>() is { } recorder
            ? recorder.RecordAsync(
                new SecurityEvent(key)
                {
                    AccountUserId = row.UserId,
                    UserId = services.GetService<ICurrentUser>()?.UserId ?? row.UserId,
                    Parameters = new Dictionary<string, AuditValue>
                    {
                        ["application"] = ClientIdOf(row.Id),
                        ["name"] = row.Name,
                    },
                },
                ct)
            : Task.CompletedTask;
}
