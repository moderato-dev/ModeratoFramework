using Hangfire;
using Hangfire.Dashboard;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Moderato.Jobs.Hangfire;

/// <summary>Chooses the Hangfire adapter.</summary>
public static class HangfireJobsBuilderExtensions
{
    /// <summary>
    /// Uses Hangfire (core, SQL Server storage in its own schema) as the job adapter: durable, several servers may
    /// share the storage. Registers the storage, the adapter's ports and, unless
    /// <see cref="HangfireJobsOptions.IsServerEnabled"/> is off, a Hangfire server with the adapter's recurring
    /// scheduler. Hangfire's static configuration is not used.
    /// </summary>
    /// <param name="jobs">The job runtime builder.</param>
    /// <param name="connectionStringName">The connection string in configuration
    /// (<c>ConnectionStrings:&lt;name&gt;</c>).</param>
    /// <param name="configure">Schema, queues, workers, polling, shutdown.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static ModeratoJobsBuilder UseHangfire(
        this ModeratoJobsBuilder jobs,
        string connectionStringName,
        Action<HangfireJobsOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionStringName);
        var options = new HangfireJobsOptions();
        configure?.Invoke(options);
        return jobs.UseAdapter("Hangfire", services =>
        {
            services.TryAddSingleton(TimeProvider.System);
            services.AddSingleton(options);
            services.AddSingleton(new JobProcessing(options.IsServerEnabled, IsCrossProcess: true));
            services.AddSingleton(provider => new HangfireJobsStorage(
                ConnectionString(provider, connectionStringName),
                options,
                provider.GetRequiredService<TimeProvider>()));
            services.AddSingleton(
                provider => new HangfireJobBackend(
                    provider.GetRequiredService<HangfireJobsStorage>(),
                    provider.GetRequiredService<TimeProvider>()));
            services.AddSingleton<IJobBackend>(provider => provider.GetRequiredService<HangfireJobBackend>());
            services.AddSingleton<IRecurringJobBackend>(provider => provider.GetRequiredService<HangfireJobBackend>());
            services.AddSingleton(provider => new HangfireJobRunner(provider.GetRequiredService<IJobExecutor>()));
            services.AddSingleton(provider => new HangfireRecurringScheduler(
                provider.GetRequiredService<HangfireJobsStorage>(),
                provider.GetRequiredService<IJobExecutor>(),
                provider.GetRequiredService<TimeProvider>(),
                Logger<HangfireRecurringScheduler>(provider)));

            // The dashboard (MapModeratoJobsDashboard) needs these; its actions go through the adapter's filters.
            services.TryAddSingleton<IGlobalConfiguration>(_ => GlobalConfiguration.Configuration);
            services.TryAddSingleton(_ => DashboardRoutes.Routes);
            services.TryAddSingleton<IBackgroundJobClientFactory>(
                provider => new DashboardClientFactory(provider.GetRequiredService<HangfireJobsStorage>()));

            services.AddHostedService(
                provider => new HangfireSchemaInitializer(provider.GetRequiredService<HangfireJobsStorage>(), options));
            if (options.IsServerEnabled)
            {
                services.AddHostedService(provider => new HangfireJobsServer(
                    provider.GetRequiredService<HangfireJobsStorage>(),
                    options,
                    provider.GetRequiredService<HangfireRecurringScheduler>(),
                    provider,
                    provider.GetRequiredService<TimeProvider>(),
                    Logger<HangfireJobsServer>(provider)));
            }
        });
    }

    private static string ConnectionString(IServiceProvider provider, string name) =>
        provider.GetService<IConfiguration>()?.GetConnectionString(name) is { Length: > 0 } connectionString
            ? connectionString
            : throw new InvalidOperationException(
                $"The Hangfire job adapter needs connection string 'ConnectionStrings:{name}' in the host's "
                + "configuration (IConfiguration).");

    private static ILogger<T> Logger<T>(IServiceProvider provider) =>
        (provider.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance).CreateLogger<T>();

    private sealed class DashboardClientFactory(
        HangfireJobsStorage storage
    ) : IBackgroundJobClientFactory
    {
        public IBackgroundJobClient GetClient(JobStorage jobStorage) =>
            ReferenceEquals(jobStorage, storage.Storage)
                ? storage.Client
                : new BackgroundJobClient(jobStorage, storage.Filters);
    }
}
