using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Moderato.Modules.Settings.Application;
using Moderato.Modules.Settings.Infrastructure.Database;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Infrastructure;

// All stored values and limits of this instance in memory: options are read synchronously, so nothing is loaded on
// first use.
internal sealed partial class SettingValues : ISettingValueSource, IDisposable
{
    private readonly IServiceScopeFactory _scopes;
    private readonly Dictionary<string, SettingDefinition> _definitions;
    private readonly ILogger<SettingValues> _logger;
    private readonly SemaphoreSlim _refreshing = new(1, 1);
    private volatile Loaded _loaded = new(
        Revision: -1,
        new Dictionary<ValueKey, string>(),
        new Dictionary<ValueKey, StoredSettingLimit>());
    private CancellationTokenSource _reload = new();

    public SettingValues(
        IServiceScopeFactory scopes,
        IEnumerable<SettingsDefinition> definitions,
        ILogger<SettingValues> logger)
    {
        _scopes = scopes;
        _definitions = definitions.SelectMany(definition => definition.Settings).ToDictionary(
            setting => setting.Key,
            StringComparer.Ordinal);
        _logger = logger;
    }

    public string? Find(SettingLayer layer, string scope, string key) =>
        _loaded.Values.GetValueOrDefault(new ValueKey(layer, scope, key));

    public IReadOnlyList<StoredSettingValue> FindAll(string key) =>
        [.. _loaded.Values.Where(value => value.Key.Key == key)
            .Select(value => new StoredSettingValue(value.Key.Layer, value.Key.Scope, value.Value))];

    public StoredSettingLimit? FindLimit(SettingLayer layer, string scope, string key) =>
        _loaded.Limits.GetValueOrDefault(new ValueKey(layer, scope, key));

    public IChangeToken GetReloadToken() => new CancellationChangeToken(Volatile.Read(ref _reload).Token);

    // The revision now in memory.
    public async Task<long> RefreshAsync(CancellationToken cancellationToken)
    {
        await _refreshing.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var scope = _scopes.CreateAsyncScope();
            await using var _ = scope.ConfigureAwait(false);
            var db = scope.ServiceProvider.GetRequiredService<SettingsDbContext>();

            // Before the values: a change in between is loaded now and once more by the next refresh, never missed.
            var revision = await db.Revisions.Select(r => r.Revision).SingleAsync(cancellationToken)
                .ConfigureAwait(false);
            if (revision == _loaded.Revision)
                return revision;

            var rows = await db.Values.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
            var limits = await db.Limits.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
            _loaded = new Loaded(
                revision,
                rows.Where(IsUsable).ToDictionary(
                    row => new ValueKey(row.Layer, row.Scope, row.Key),
                    row => row.Value),
                limits.Where(IsUsable).ToDictionary(
                    row => new ValueKey(row.Layer, row.Scope, row.Key),
                    row => new StoredSettingLimit(row.Limit, row.IsLocked)));
            SignalReload();
            return revision;
        }
        finally
        {
            _refreshing.Release();
        }
    }

    // After a committed change, or on the timer: a failure keeps the values in use, the next refresh tries again.
    public async Task TryRefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            await RefreshAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException
            || !cancellationToken.IsCancellationRequested)
        {
            LogRefreshFailed(exception);
        }
    }

    public void Dispose()
    {
        _refreshing.Dispose();
        _reload.Dispose();
    }

    private bool IsUsable(SettingValueRow row)
    {
        if (!_definitions.TryGetValue(row.Key, out var setting) || !setting.Layers.Contains(row.Layer))
        {
            LogUnknown(row.Key, row.Layer);
            return false;
        }

        if (setting.CanRead(row.Value))
            return true;

        LogUnreadable(row.Key, row.Layer, setting.ValueType.Name);
        return false;
    }

    // An unreadable limit still counts for its lock.
    private bool IsUsable(SettingLimitRow row)
    {
        if (!_definitions.TryGetValue(row.Key, out var setting) || !setting.Layers.Any(layer => layer >= row.Layer))
        {
            LogUnknown(row.Key, row.Layer);
            return false;
        }

        if (row.Limit is not null && !setting.CanReadLimit(row.Limit))
            LogUnreadableLimit(row.Key, row.Layer, setting.ValueType.Name);

        return true;
    }

    private void SignalReload()
    {
        var previous = Interlocked.Exchange(ref _reload, new CancellationTokenSource());
        try
        {
            previous.Cancel();
        }
        catch (AggregateException exception)
        {
            // IOptionsMonitor builds the options at once, and throws when a stored value is no longer valid.
            LogInvalid(exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Stored setting {Key} ({Layer}) is not defined in code any more: it is ignored")]
    private partial void LogUnknown(string key, SettingLayer layer);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "Stored setting {Key} ({Layer}) is not a {Type}: it is ignored")]
    private partial void LogUnreadable(string key, SettingLayer layer, string type);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "The stored limit of setting {Key} ({Layer}) does not fit a {Type}: it is ignored")]
    private partial void LogUnreadableLimit(string key, SettingLayer layer, string type);

    [LoggerMessage(Level = LogLevel.Error, Message = "Stored settings are not valid: reading them fails")]
    private partial void LogInvalid(Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Settings could not be refreshed: the last values stay in use")]
    private partial void LogRefreshFailed(Exception exception);

    private readonly record struct ValueKey(SettingLayer Layer, string Scope, string Key);

    private sealed record Loaded(
        long Revision,
        IReadOnlyDictionary<ValueKey, string> Values,
        IReadOnlyDictionary<ValueKey, StoredSettingLimit> Limits
    );
}
