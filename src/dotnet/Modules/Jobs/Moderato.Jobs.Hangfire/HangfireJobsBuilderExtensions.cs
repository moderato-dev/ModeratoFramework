using Hangfire;
using Hangfire.Dashboard;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs.Hangfire;

/// <summary>Chooses the Hangfire adapter.</summary>
public static class HangfireJobsBuilderExtensions
{
    /// <summary>Uses Hangfire on SQL Server as the job adapter: durable, and several servers may share the storage.
    /// Runs a Hangfire server unless <see cref="HangfireJobsOptions.IsServerEnabled"/> is off.
    /// <paramref name="connectionStringName"/> is a name under <c>ConnectionStrings</c>, else
    /// <paramref name="fallbackName"/> (by convention <c>Default</c>, as the Migrator).</summary>
    public static ModeratoJobsBuilder UseHangfire(
        this ModeratoJobsBuilder jobs,
        string connectionStringName,
        Action<HangfireJobsOptions>? configure = null,
        string? fallbackName = null)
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
                ConnectionString(provider, connectionStringName, fallbackName),
                options,
                provider.GetRequiredService<TimeProvider>()));
            services.AddSingleton(
                provider => new HangfireJobBackend(
                    provider.GetRequiredService<HangfireJobsStorage>(),
                    provider.GetRequiredService<TimeProvider>()));
            services.AddSingleton<IJobBackend>(provider => provider.GetRequiredService<HangfireJobBackend>());
            services.AddSingleton<IRecurringJobBackend>(provider => provider.GetRequiredService<HangfireJobBackend>());
            services.AddSingleton<IDeadJobs>(
                provider => new HangfireDeadJobs(provider.GetRequiredService<HangfireJobsStorage>()));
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

    private static string ConnectionString(IServiceProvider provider, string name, string? fallbackName)
    {
        var configuration = provider.GetService<IConfiguration>();
        var connectionString = configuration?.GetConnectionString(name)
            ?? (fallbackName is null ? null : configuration?.GetConnectionString(fallbackName));
        if (!string.IsNullOrWhiteSpace(connectionString))
            return connectionString;

        var fallback = fallbackName is null ? "" : $" (or 'ConnectionStrings:{fallbackName}')";
        throw new InvalidOperationException(
            $"The Hangfire job adapter needs connection string 'ConnectionStrings:{name}'{fallback} in the host's "
            + "configuration (IConfiguration).");
    }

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
