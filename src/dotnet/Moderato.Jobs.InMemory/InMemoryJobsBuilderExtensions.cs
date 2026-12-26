using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs.InMemory;

/// <summary>Chooses the in-memory adapter.</summary>
public static class InMemoryJobsBuilderExtensions
{
    /// <summary>Uses the in-memory adapter (<see cref="InMemoryJobs"/>, singleton): non-durable, jobs are lost on
    /// restart. For tests and local runs. Uses the registered <see cref="TimeProvider"/>
    /// (<see cref="TimeProvider.System"/> if none).</summary>
    /// <param name="jobs">The job runtime builder.</param>
    /// <param name="configure">Worker and poll interval.</param>
    public static ModeratoJobsBuilder UseInMemory(
        this ModeratoJobsBuilder jobs,
        Action<InMemoryJobsOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        var options = new InMemoryJobsOptions();
        configure?.Invoke(options);
        return jobs.UseAdapter("InMemory", services =>
        {
            services.TryAddSingleton(TimeProvider.System);
            services.AddSingleton(options);
            services.AddSingleton(new JobProcessing(options.IsWorkerEnabled, IsCrossProcess: false));
            services.AddSingleton(provider => new InMemoryJobs(provider.GetRequiredService<TimeProvider>(), provider));
            services.AddSingleton<IJobBackend>(provider => provider.GetRequiredService<InMemoryJobs>());
            services.AddSingleton<IDeadJobs>(provider => provider.GetRequiredService<InMemoryJobs>());
            services.AddSingleton<IRecurringJobBackend>(provider => provider.GetRequiredService<InMemoryJobs>());
            if (options.IsWorkerEnabled)
            {
                services.AddHostedService(provider => new InMemoryJobsWorker(
                    provider.GetRequiredService<InMemoryJobs>(),
                    options,
                    provider.GetRequiredService<TimeProvider>(),
                    (provider.GetService<ILoggerFactory>()
                        ?? NullLoggerFactory.Instance).CreateLogger<InMemoryJobsWorker>()));
            }
        });
    }
}
