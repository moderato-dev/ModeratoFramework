using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moderato.Context;
using Moderato.Jobs.Abstractions;

namespace Moderato.Jobs;

/// <summary>Registers jobs per module and the job runtime per host. Explicit, no scanning.</summary>
public static class JobsServiceCollectionExtensions
{
    /// <summary>Registers the jobs and recurring jobs of a module, in its <c>IModule.Install</c>. A module adds its
    /// jobs once; job names and recurring IDs start with the module name; one job per arguments type in the whole
    /// host.</summary>
    public static IServiceCollection AddJobs(
        this IServiceCollection services,
        string moduleName,
        Action<ModuleJobsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        if (!Modularity.ModuleName.IsValid(moduleName))
        {
            throw new ArgumentException(
                $"'{moduleName}' is not a module name ({Modularity.ModuleName.Pattern}).",
                nameof(moduleName));
        }

        var existing = services.Select(d => d.IsKeyedService
            ? null
            : d.ImplementationInstance).OfType<ModuleJobs>().ToList();
        if (existing.Exists(m => m.ModuleName == moduleName))
        {
            throw new InvalidOperationException(
                $"The jobs of module '{moduleName}' are added twice; call AddJobs once per module.");
        }

        var builder = new ModuleJobsBuilder(moduleName);
        configure(builder);
        var module = builder.Build();
        foreach (var job in module.Jobs)
        {
            if (existing.SelectMany(m => m.Jobs).FirstOrDefault(j => j.ArgsType == job.ArgsType) is { } other)
            {
                throw new InvalidOperationException(
                    $"{job.ArgsType.Name} already has job '{other.Name}'; one arguments type has one job in the whole "
                    + "host.");
            }
        }

        builder.RegisterJobClasses(services);
        return services.AddSingleton(module);
    }

    /// <summary>Adds the job runtime, once per host: <see cref="IJobScheduler"/>, <see cref="IRecurringJobs"/>,
    /// <see cref="IJobExecutor"/> and the recurring declarations, applied at start. Choose exactly one adapter in
    /// <paramref name="configure"/> (<c>UseInMemory()</c>, <c>UseHangfire(…)</c>).</summary>
    /// <exception cref="InvalidOperationException">No adapter, more than one, or the runtime is added
    /// twice.</exception>
    public static IServiceCollection AddModeratoJobs(
        this IServiceCollection services,
        Action<ModeratoJobsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        if (services.Any(d => d.ServiceType == typeof(JobsRuntimeOptions)))
        {
            throw new InvalidOperationException("AddModeratoJobs is called twice; call it once, in the host.");
        }

        var builder = new ModeratoJobsBuilder(services);
        configure(builder);
        var adapter = builder.AdapterName
            ?? throw new InvalidOperationException(
                "No job adapter: call UseInMemory() or another adapter (UseHangfire(…)) in AddModeratoJobs.");
        var json = builder.JsonConfigurations.ToArray();

        services.AddModeratoContext();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(new JobsRuntimeOptions(adapter, builder.DefaultRetryPolicy, builder.RandomSource));
        services.TryAddSingleton(provider => new JobRegistry(provider.GetServices<ModuleJobs>()));
        services.TryAddSingleton<IJobRegistry>(provider => provider.GetRequiredService<JobRegistry>());
        services.TryAddSingleton(_ => new JobSerializer(json));
        services.TryAddSingleton(provider => new JobsMetrics(provider.GetService<IMeterFactory>()));
        services.TryAddSingleton<IJobExecutor>(provider => new JobExecutor(
            provider.GetRequiredService<JobRegistry>(),
            provider.GetRequiredService<JobSerializer>(),
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<IJobBackend>(),
            provider.GetRequiredService<JobsRuntimeOptions>(),
            provider.GetRequiredService<JobsMetrics>(),
            provider.GetRequiredService<TimeProvider>(),
            Logger<JobExecutor>(provider)));
        services.TryAddScoped<IJobScheduler>(provider => new JobScheduler(
            provider.GetRequiredService<JobRegistry>(),
            provider.GetRequiredService<JobSerializer>(),
            provider.GetRequiredService<IContextPropagator>(),
            provider.GetRequiredService<IJobBackend>(),
            provider.GetRequiredService<TimeProvider>()));
        services.TryAddScoped<IRecurringJobs>(provider => new RecurringJobs(
            provider.GetRequiredService<JobRegistry>(),
            provider.GetRequiredService<JobSerializer>(),
            provider.GetRequiredService<IRecurringJobBackend>(),
            provider.GetRequiredService<ICurrentUser>()));
        services.AddHostedService(provider => new RecurringJobsSynchronizer(
            provider.GetRequiredService<JobRegistry>(),
            new RecurringJobs(
                provider.GetRequiredService<JobRegistry>(),
                provider.GetRequiredService<JobSerializer>(),
                provider.GetRequiredService<IRecurringJobBackend>(),
                user: null),
            provider.GetRequiredService<IRecurringJobBackend>(),
            provider.GetRequiredService<IServiceProviderIsService>(),
            Logger<RecurringJobsSynchronizer>(provider)));
        return services;
    }

    /// <summary>Replaces the job adapter the host chose with another, after the host registered its services: for a
    /// test fixture that runs the production adapter (<c>ConfigureTestServices</c>) while the host uses the in-memory
    /// one in <c>Testing</c>. The jobs, the retry policy and the JSON options of the host stay.</summary>
    /// <exception cref="InvalidOperationException">The host has no job runtime yet, or no new adapter is
    /// chosen.</exception>
    public static IServiceCollection ReplaceModeratoJobsAdapter(
        this IServiceCollection services,
        Action<ModeratoJobsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        var runtime = services.SingleOrDefault(d => d.ServiceType == typeof(JobsRuntimeOptions))
            ?? throw new InvalidOperationException("No job adapter to replace: the host calls AddModeratoJobs first.");
        var adapter = services.Single(d => d.ServiceType == typeof(JobsAdapterRegistration));
        foreach (var descriptor in ((JobsAdapterRegistration)adapter.ImplementationInstance!).Descriptors)
            services.Remove(descriptor);
        services.Remove(adapter);
        services.Remove(runtime);

        var builder = new ModeratoJobsBuilder(services);
        configure(builder);
        var name = builder.AdapterName
            ?? throw new InvalidOperationException(
                "No job adapter: call UseHangfire(…) or another adapter in ReplaceModeratoJobsAdapter.");
        services.AddSingleton(((JobsRuntimeOptions)runtime.ImplementationInstance!) with { AdapterName = name });
        return services;
    }

    // Logging is optional: a host without AddLogging still runs jobs.
    private static ILogger Logger<T>(IServiceProvider provider) =>
        (provider.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance).CreateLogger<T>();
}
