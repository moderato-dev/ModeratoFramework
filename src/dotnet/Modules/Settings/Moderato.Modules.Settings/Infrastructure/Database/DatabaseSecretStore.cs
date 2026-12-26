using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Settings;

namespace Moderato.Modules.Settings.Infrastructure.Database;

internal sealed class DatabaseSecretStore(
    IServiceScopeFactory scopes,
    IDataProtectionProvider dataProtection
) : ISecretStore
{
    // Stable: another purpose cannot decrypt the stored values.
    private const string Purpose = "Moderato.Settings.Secrets.v1";

    public Task SetAsync(string name, string value, CancellationToken cancellationToken)
    {
        var protectedValue = ProtectorOf(name).Protect(value);
        return ExecuteAsync(
            async (db, ct) =>
            {
                db.ChangeTracker.Clear();
                if (await db.Secrets.SingleOrDefaultAsync(s => s.Name == name, ct).ConfigureAwait(false) is { } stored)
                    stored.ProtectedValue = protectedValue;
                else
                    db.Secrets.Add(new SettingSecretRow { Name = name, ProtectedValue = protectedValue });
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                return true;
            },
            cancellationToken);
    }

    public async Task<string?> FindAsync(string name, CancellationToken cancellationToken)
    {
        var protectedValue = await ExecuteAsync(
            (db, ct) => db.Secrets.Where(s => s.Name == name).Select(s => s.ProtectedValue).SingleOrDefaultAsync(ct),
            cancellationToken).ConfigureAwait(false);
        if (protectedValue is null)
            return null;

        try
        {
            return ProtectorOf(name).Unprotect(protectedValue);
        }
        catch (CryptographicException exception)
        {
            throw new InvalidOperationException(
                $"The secret '{name}' cannot be decrypted: its key is not in this host's key ring, or the application "
                + "name of Data Protection changed. Restore the key ring, or set the secret again.",
                exception);
        }
    }

    public Task DeleteAsync(string name, CancellationToken cancellationToken) => ExecuteAsync(
        (db, ct) => db.Secrets.Where(s => s.Name == name).ExecuteDeleteAsync(ct),
        cancellationToken);

    // The name is part of the purpose: a value copied to the row of another tenant does not decrypt.
    private IDataProtector ProtectorOf(string name) => dataProtection.CreateProtector(Purpose, name);

    private async Task<T> ExecuteAsync<T>(
        Func<SettingsDbContext, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using var _ = scope.ConfigureAwait(false);
        var db = scope.ServiceProvider.GetRequiredService<SettingsDbContext>();
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(
            ct => operation(db, ct),
            cancellationToken).ConfigureAwait(false);
    }
}
