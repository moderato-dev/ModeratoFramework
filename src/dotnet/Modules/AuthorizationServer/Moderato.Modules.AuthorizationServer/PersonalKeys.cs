using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.AuthorizationServer;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class PersonalKeys(
    AuthorizationServerDbContext database,
    PermissionGroups groups,
    PersonalKeyGroups allowed,
    IOptionsMonitor<AuthorizationServerOptions> options,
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

        CheckExpiry(key.ExpiresAt);
        string[] chosen = [.. key.PermissionGroups.Distinct(StringComparer.Ordinal)];
        if (chosen.Length == 0)
            throw Invalid("Choose at least one permission group.", nameof(key));

        if (chosen.FirstOrDefault(group => !allowed.Names.Contains(group) || !groups.Names.Contains(group)) is { } no)
            throw Invalid($"A personal key cannot have the permission group '{no}'.", nameof(key));

        string[] tenants =
        [
            .. (key.Tenants.Count > 0
                ? key.Tenants
                : services.GetService<ITenantContext>()?.TenantId is { } current ? [current] : [])
                .Select(tenant => tenant.ToString()).Distinct(StringComparer.OrdinalIgnoreCase),
        ];
        var row = new PersonalKeyRow
        {
            Id = Guid.CreateVersion7(),
            UserId = user.ToString(),
            Scheme = scheme,
            Name = key.Name.Trim(),
            Groups = string.Join(' ', chosen),
            Tenants = string.Join(' ', tenants),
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

    public async Task<CreatedPersonalKey?> RegenerateAsync(
        AppUserId user,
        Guid id,
        DateTimeOffset expiresAt,
        CancellationToken ct)
    {
        CheckExpiry(expiresAt);
        if (await FindAsync(user, id, ct) is not { RevokedAt: null } row)
            return null;

        row.ExpiresAt = expiresAt;
        var secret = NewSecret(row);
        await database.SaveChangesAsync(ct);
        return new CreatedPersonalKey(InfoOf(row), secret);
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

    private static ArgumentException Invalid(string message, string parameter) => new(message, parameter);

    private static PersonalKeyInfo InfoOf(PersonalKeyRow row) => new(
        row.Id,
        row.Name,
        row.Prefix,
        row.GroupNames,
        [.. row.TenantIds.Select(tenant => TenantId.Parse(tenant, CultureInfo.InvariantCulture))],
        row.CreatedAt,
        row.ExpiresAt,
        row.RevokedAt);

    private static string NewSecret(PersonalKeyRow row)
    {
        var secret = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(SecretBytes));
        row.SecretHash = SHA256.HashData(Encoding.ASCII.GetBytes(secret));
        var text = $"{SecretPrefix}{row.Id:N}{secret}";
        row.Prefix = text[..ShownPrefixLength];
        return text;
    }

    private void CheckExpiry(DateTimeOffset expiresAt)
    {
        var now = time.GetUtcNow();
        var longest = options.CurrentValue.PersonalKeyMaximumLifetime;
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
