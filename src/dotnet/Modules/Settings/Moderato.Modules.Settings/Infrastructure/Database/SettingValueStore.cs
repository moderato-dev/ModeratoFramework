using Microsoft.EntityFrameworkCore;
using Moderato.Context;
using Moderato.Modules.Settings.Application;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Infrastructure.Database;

internal sealed class SettingValueStore(
    SettingsDbContext db,
    SettingValues cache,
    SecretChanges secretChanges,
    ICurrentUser currentUser,
    TimeProvider time
) : ISettingValueStore
{
    public Task<long> RefreshAsync(CancellationToken cancellationToken) => cache.RefreshAsync(cancellationToken);

    public Task TryRefreshAsync(CancellationToken cancellationToken) => cache.TryRefreshAsync(cancellationToken);

    public IReadOnlyList<StoredSettingValue> FindAll(string key) => cache.FindAll(key);

    public string? FindPlatformLimit(string key) =>
        cache.FindLimit(SettingLayer.Platform, ISettingValueSource.PlatformScope, key)?.Limit;

    public Task<bool> TrySaveAsync(
        long revision,
        SettingLayer layer,
        string scope,
        SettingsUpdate update,
        CancellationToken cancellationToken) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(
            ct => TrySaveOnceAsync(revision, layer, scope, update, ct),
            cancellationToken);

    private async Task<bool> TrySaveOnceAsync(
        long revision,
        SettingLayer layer,
        string scope,
        SettingsUpdate update,
        CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using var _ = transaction.ConfigureAwait(false);

        // First: its row lock puts changes one after the other, so no change is checked against values that are gone.
        var increased = await db.Revisions.Where(row => row.Revision == revision).ExecuteUpdateAsync(
            row => row.SetProperty(r => r.Revision, r => r.Revision + 1),
            cancellationToken).ConfigureAwait(false);
        if (increased != 1)
            return false;

        await ApplyValuesAsync(layer, scope, update.Values, cancellationToken).ConfigureAwait(false);
        await ApplyLimitsAsync(layer, scope, update.Limits, cancellationToken).ConfigureAwait(false);
        db.Corrections.AddRange(update.Corrections.Select(correction => new SettingCorrectionRow
        {
            Id = Guid.CreateVersion7().ToString(),
            Key = correction.Key,
            Correction = correction.Value,
            RequestedBy = currentUser.UserId ?? currentUser.TriggeredByUserId,
            RequestedAt = time.GetUtcNow(),
        }));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        // Between saving and committing: a store that fails leaves the settings and their audit record unchanged.
        await secretChanges.SaveAsync(update.Secrets, cancellationToken).ConfigureAwait(false);
        // Not cancellable: the secrets are already replaced.
        await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false);
        return true;
    }

    private async Task ApplyValuesAsync(
        SettingLayer layer,
        string scope,
        IReadOnlyDictionary<string, string?> values,
        CancellationToken cancellationToken)
    {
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
    }

    private async Task ApplyLimitsAsync(
        SettingLayer layer,
        string scope,
        IReadOnlyDictionary<string, StoredSettingLimit?> limits,
        CancellationToken cancellationToken)
    {
        var keys = limits.Keys.ToList();
        var stored = await db.Limits
            .Where(l => l.Layer == layer && l.Scope == scope && keys.Contains(l.Key))
            .ToDictionaryAsync(l => l.Key, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);
        foreach (var (key, limit) in limits)
        {
            var row = stored.GetValueOrDefault(key);
            if (limit is null)
            {
                if (row is not null)
                    db.Limits.Remove(row);

                continue;
            }

            if (row is null)
            {
                row = new SettingLimitRow { Layer = layer, Scope = scope, Key = key };
                db.Limits.Add(row);
            }

            row.Limit = limit.Limit;
            row.IsLocked = limit.IsLocked;
        }
    }
}
