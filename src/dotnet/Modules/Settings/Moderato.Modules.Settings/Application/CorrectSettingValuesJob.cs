using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.Context;
using Moderato.Jobs.Abstractions;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Settings;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Settings.Application;

internal sealed record CorrectSettingValuesArgs;

// Changes only values that do not fit, each in the scope of its tenant for the audit record: a second run finds none.
internal sealed partial class CorrectSettingValuesJob(
    ISettingCorrectionStore corrections,
    ISettingValueStore values,
    IEnumerable<SettingsDefinition> definitions,
    IServiceScopeFactory scopes,
    ILogger<CorrectSettingValuesJob> logger
) : IJob<CorrectSettingValuesArgs>
{
    public static string Name => "settings.correct-values";

    public async Task<JobOutcome> ExecuteAsync(
        CorrectSettingValuesArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        var waiting = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            // The same revision before and after: the corrections belong to the limits in memory. A later change makes
            // the save fail.
            var revision = await values.RefreshAsync(cancellationToken).ConfigureAwait(false);
            var pending = await corrections.FindPendingAsync(cancellationToken).ConfigureAwait(false);
            if (await values.RefreshAsync(cancellationToken).ConfigureAwait(false) != revision)
                continue;

            if (pending.FirstOrDefault(c => !waiting.Contains(c.Id)) is not { } correction)
                return JobOutcome.Succeeded;

            var definition = definitions.FirstOrDefault(d => d.Settings.Any(s => s.Key == correction.Key));
            if (definition is null)
            {
                // Another host of the app may have the module.
                LogUnknown(correction.Id, correction.Key);
                waiting.Add(correction.Id);
                continue;
            }

            var setting = definition.Settings.Single(s => s.Key == correction.Key);
            if (correction.Limit is not null && !setting.CanReadLimit(correction.Limit))
                LogUnreadable(correction.Id, correction.Key, setting.ValueType.Name);
            else if (!await TryCorrectAllAsync(definition, setting, correction, revision, cancellationToken)
                .ConfigureAwait(false))
                continue;

            await corrections.CompleteAsync(correction.Id, cancellationToken).ConfigureAwait(false);
            await values.TryRefreshAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // False: an admin changed a setting in the meantime, so the values and limits in memory are old.
    private async Task<bool> TryCorrectAllAsync(
        SettingsDefinition definition,
        SettingDefinition setting,
        PendingCorrection correction,
        long revision,
        CancellationToken cancellationToken)
    {
        var platformLimit = values.FindPlatformLimit(setting.Key);
        foreach (var stored in values.FindAll(setting.Key).OrderBy(value => value.Layer))
        {
            // The platform's own limit holds for its value too.
            if (setting.Fits(stored.Json, platformLimit, correction.Limit))
                continue;

            var corrected = correction.Correction == SettingCorrection.Nearest
                ? setting.NearestTo(stored.Json, platformLimit, correction.Limit)
                : null;
            var update = new SettingsUpdate(
                new Dictionary<string, string?>(StringComparer.Ordinal) { [setting.Key] = corrected },
                new Dictionary<string, SecretValue?>(),
                new Dictionary<string, StoredSettingLimit?>(),
                new Dictionary<string, SettingCorrection>());

            var scope = scopes.CreateAsyncScope();
            await using var _ = scope.ConfigureAwait(false);
            EnterScope(scope.ServiceProvider, stored, correction.RequestedBy);
            if (!definition.IsValidAfter(scope.ServiceProvider, stored.Layer, stored.Scope, update))
            {
                LogInvalid(setting.Key, stored.Layer, stored.Scope);
                continue;
            }

            if (!await scope.ServiceProvider.GetRequiredService<ISettingValueStore>()
                .TrySaveAsync(revision, stored.Layer, stored.Scope, update, cancellationToken)
                .ConfigureAwait(false))
            {
                return false;
            }

            revision++;
        }

        return true;
    }

    private static void EnterScope(IServiceProvider scope, StoredSettingValue stored, string? requestedBy)
    {
        if (stored.Layer == SettingLayer.Tenant)
        {
            scope.GetRequiredService<TenantContextAccessor>().Set(
                TenantId.Parse(stored.Scope, provider: null));
        }

        var user = scope.GetRequiredService<CurrentUserAccessor>();
        if (requestedBy is not null)
            user.Set(requestedBy);

        // The job does the work; the admin who asked becomes the user who triggered it (ADR-0068).
        user.RunAsSystem(SystemActors.Job(Name));
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Correction {Id} waits: this host has no setting {Key}")]
    private partial void LogUnknown(string id, string key);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "Correction {Id} is skipped: its limit does not fit setting {Key}, a {Type}")]
    private partial void LogUnreadable(string id, string key, string type);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Setting {Key} ({Layer} {Scope}) is not corrected: its settings class refuses the result. The value "
            + "in use stays within the limit")]
    private partial void LogInvalid(string key, SettingLayer layer, string scope);
}
