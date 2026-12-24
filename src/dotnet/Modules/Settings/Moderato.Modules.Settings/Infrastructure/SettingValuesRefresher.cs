using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.OpenApi;

namespace Moderato.Modules.Settings.Infrastructure;

// Loads before any other hosted service starts, then follows the changes of other instances. A poll, not a message: a
// message reaches one instance of the app, not all.
internal sealed class SettingValuesRefresher(
    SettingValues values,
    IOptions<SettingsRefreshOptions> options,
    TimeProvider time
) : BackgroundService,
    IHostedLifecycleService
{
    private bool IsRunning => options.Value.IsEnabled && !BuildTimeDocument.IsGenerating;

    // Fails the start: running on defaults could silently weaken a policy an admin set.
    public Task StartingAsync(CancellationToken cancellationToken) =>
        IsRunning ? values.RefreshAsync(cancellationToken) : Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!IsRunning)
            return;

        using var timer = new PeriodicTimer(options.Value.Interval, time);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            await values.TryRefreshAsync(stoppingToken).ConfigureAwait(false);
    }
}
