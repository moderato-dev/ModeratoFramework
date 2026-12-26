using Moderato.Modules.AuthorizationServer.Infrastructure.Database;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.AuthorizationServer;

// Looks a key up for a request: no tenant yet, so a scope of its own and no tenant filter.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class PersonalKeyChecks(
    IServiceScopeFactory scopes,
    TimeProvider time,
    PersonalKeyLimitPolicy limits
)
{
    public PersonalKeyLimitPolicy Limits => limits;

    // A tighter maximum lifetime counts for keys made before it.
    public bool IsWithinLifetime(PersonalKeyRow row, PersonalKeyLimit limit) =>
        row.ExpiresAt > time.GetUtcNow() && row.CreatedAt + limit.Longest > time.GetUtcNow();

    // Null: no such key, a wrong secret, revoked or expired.
    public async Task<PersonalKeyRow?> FindAsync(Guid id, byte[] hash, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthorizationServerDbContext>();
        var row = await database.PersonalKeys.AsNoTracking().FirstOrDefaultAsync(key => key.Id == id, ct);
        if (row is null
            || !CryptographicOperations.FixedTimeEquals(row.SecretHash, hash)
            || row.RevokedAt is not null
            || !IsWithinLifetime(row, limits.For((string?)null)))
            return null;

        var now = time.GetUtcNow();
        if (row.LastUsedAt is null || now - row.LastUsedAt > TimeSpan.FromMinutes(1))
        {
            await database.PersonalKeys.Where(key => key.Id == id)
                .ExecuteUpdateAsync(set => set.SetProperty(key => key.LastUsedAt, now), ct);
        }

        return row;
    }
}
