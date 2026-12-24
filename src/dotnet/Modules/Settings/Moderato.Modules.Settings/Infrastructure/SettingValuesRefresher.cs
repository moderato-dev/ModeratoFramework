using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.OpenApi;
using Moderato.Jobs;

namespace Moderato.Modules.Settings.Infrastructure;

// Loads before any other hosted service starts, then follows the changes of other instances. A poll, not a message: a
// message reaches one instance of the app, not all.
internal sealed class SettingValuesRefresher(
    SettingValues values,
    IOptions<SettingsRefreshOptions> options,
    IServiceProviderIsService services,
    TimeProvider time
) : BackgroundService,
    IHostedLifecycleService
{
    private bool IsRunning => options.Value.IsEnabled && !BuildTimeDocument.IsGenerating;

    // Fails the start: running on defaults could silently weaken a policy an admin set.
    public Task StartingAsync(CancellationToken cancellationToken)
    {
        if (!IsRunning)
            return Task.CompletedTask;

        if (!services.IsService(typeof(IRecurringJobs)))
        {
            throw new InvalidOperationException(
                "The settings module corrects values with a job: add the jobs runtime (AddModeratoJobs) to the host.");
        }

        return values.RefreshAsync(cancellationToken);
    }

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
