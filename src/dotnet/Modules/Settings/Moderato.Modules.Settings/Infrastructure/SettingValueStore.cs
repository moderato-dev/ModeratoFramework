using Microsoft.EntityFrameworkCore;
using Moderato.Modules.Settings.Application;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Infrastructure;

internal sealed class SettingValueStore(
    SettingsDbContext db,
    SettingValues cache,
    Func<ISecretStore?> secretStore
) : ISettingValueStore
{
    public async Task SaveAsync(
        SettingLayer layer,
        string scope,
        IReadOnlyDictionary<string, string?> values,
        IReadOnlyDictionary<string, SecretValue?> secrets,
        CancellationToken cancellationToken)
    {
        await db.Database.CreateExecutionStrategy().ExecuteAsync(
            ct => SaveOnceAsync(layer, scope, values, secrets, ct),
            cancellationToken).ConfigureAwait(false);
        await cache.TryRefreshAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task SaveOnceAsync(
        SettingLayer layer,
        string scope,
        IReadOnlyDictionary<string, string?> values,
        IReadOnlyDictionary<string, SecretValue?> secrets,
        CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using var _ = transaction.ConfigureAwait(false);

        // First: its row lock puts changes one after the other, so revisions are committed in order.
        var increased = await db.Revisions.ExecuteUpdateAsync(
            row => row.SetProperty(r => r.Revision, r => r.Revision + 1),
            cancellationToken).ConfigureAwait(false);
        if (increased != 1)
            throw new InvalidOperationException($"{SettingsTables.RevisionTableName} must have exactly one row.");

        var keys = values.Keys.ToList();
        var stored = await db.Values
            .Where(v => v.Layer == layer && v.Scope == scope && keys.Contains(v.Key))
            .ToDictionaryAsync(v => v.Key, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);
        foreach (var (key, value) in values)
        {
            var row = stored.GetValueOrDefault(key);
            if (value is null)
            {
                if (row is not null)
                    db.Values.Remove(row);
            }
            else if (row is null)
            {
                db.Values.Add(new SettingValueRow { Layer = layer, Scope = scope, Key = key, Value = value });
            }
            else
            {
                row.Value = value;
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        // Between saving and committing: a store that fails leaves the settings and their audit record unchanged.
        foreach (var (name, secret) in secrets)
            await SaveSecretAsync(name, secret, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private Task SaveSecretAsync(string name, SecretValue? secret, CancellationToken cancellationToken)
    {
        var store = secretStore()
            ?? throw new InvalidOperationException($"The host has no secret store for '{name}'.");
        return secret is null
            ? store.DeleteAsync(name, cancellationToken)
            : store.SetAsync(name, secret.Reveal(), cancellationToken);
    }
}
