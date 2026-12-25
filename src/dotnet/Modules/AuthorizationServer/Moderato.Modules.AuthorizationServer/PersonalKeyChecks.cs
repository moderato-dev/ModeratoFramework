using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.AuthorizationServer;

// Looks a key up for a request: no tenant yet, so a scope of its own and no tenant filter.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class PersonalKeyChecks(
    IServiceScopeFactory scopes,
    TimeProvider time
)
{
    // Null: no such key, a wrong secret, revoked or expired.
    public async Task<PersonalKeyRow?> FindAsync(Guid id, byte[] hash, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthorizationServerDbContext>();
        var row = await database.PersonalKeys.AsNoTracking().FirstOrDefaultAsync(key => key.Id == id, ct);
        return row is not null
            && CryptographicOperations.FixedTimeEquals(row.SecretHash, hash)
            && row.RevokedAt is null
            && row.ExpiresAt > time.GetUtcNow()
                ? row
                : null;
    }
}
