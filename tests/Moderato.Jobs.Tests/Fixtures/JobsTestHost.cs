using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Moderato.Auditing;
using Moderato.Context;
using Moderato.Jobs.Abstractions;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.StronglyTypedValues;

namespace Moderato.Jobs.Tests.Fixtures;

/// <summary>
/// Module <c>shop</c> with the given jobs, the recording adapter, fake time (2026-06-01 10:00 UTC), multi-tenancy with
/// a fake catalog, auditing, logging into a <see cref="LogRecorder"/> and jitter fixed at 0.5 (none).
/// </summary>
public sealed class JobsTestHost : IAsyncDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);

    private JobsTestHost(ServiceProvider provider)
    {
        Provider = provider;
    }

    public ServiceProvider Provider { get; }

    public FakeTimeProvider Time => (FakeTimeProvider)Provider.GetRequiredService<TimeProvider>();

    public JobProbe Probe => Provider.GetRequiredService<JobProbe>();

    public RecordingBackend Backend => Provider.GetRequiredService<RecordingBackend>();

    public FakeTenantCatalog Tenants => Provider.GetRequiredService<FakeTenantCatalog>();

    public LogRecorder Logs => Provider.GetRequiredService<LogRecorder>();

    public IJobExecutor Executor => Provider.GetRequiredService<IJobExecutor>();

    public static JobsTestHost Create(
        Action<ModuleJobsBuilder> jobs,
        Action<ModeratoJobsBuilder>? host = null,
        Action<IServiceCollection>? services = null) =>
        new(
            Services(jobs, host, services).BuildServiceProvider(
                new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }));

    public static IServiceCollection Services(
        Action<ModuleJobsBuilder> jobs,
        Action<ModeratoJobsBuilder>? host = null,
        Action<IServiceCollection>? services = null)
    {
        var collection = new ServiceCollection();
        collection.AddSingleton<LogRecorder>();
        collection.AddSingleton<ILoggerProvider>(provider => provider.GetRequiredService<LogRecorder>());
        collection.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace));
        collection.AddMetrics();
        collection.AddSingleton<TimeProvider>(new FakeTimeProvider(Start));
        collection.AddSingleton<JobProbe>();
        collection.AddSingleton<RecordingBackend>();
        collection.AddSingleton<FakeTenantCatalog>();
        collection.AddSingleton<ITenantCatalog>(provider => provider.GetRequiredService<FakeTenantCatalog>());
        collection.TryAddEnumerable(
            ServiceDescriptor.Singleton<IStronglyTypedValueCatalog>(TestsStronglyTypedValues.Catalog));
        collection.AddModeratoMultiTenancy();
        collection.AddModeratoAuditing();
        collection.AddJobs("shop", jobs);
        collection.AddModeratoJobs(builder =>
        {
            builder.RandomSource = () => 0.5;
            builder.UseAdapter("Recording", adapter => adapter
                .AddSingleton<IJobBackend>(provider => provider.GetRequiredService<RecordingBackend>())
                .AddSingleton<IRecurringJobBackend>(provider => provider.GetRequiredService<RecordingBackend>()));
            host?.Invoke(builder);
        });
        services?.Invoke(collection);
        return collection;
    }

    /// <summary>Schedules from a scope of the given tenant and user.</summary>
    public async Task<T> InScopeAsync<T>(
        Func<IJobScheduler, Task<T>> schedule,
        string? tenant = null,
        string? user = null)
    {
        await using var scope = Provider.CreateAsyncScope();
        if (tenant is not null)
        {
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenant, null));
        }

        if (user is not null)
        {
            scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(user);
        }

        return await schedule(scope.ServiceProvider.GetRequiredService<IJobScheduler>());
    }

    public async Task StartAsync()
    {
        foreach (var service in Provider.GetServices<IHostedService>())
        {
            await service.StartAsync(TestContext.Current.CancellationToken);
        }
    }

    public ValueTask DisposeAsync() => Provider.DisposeAsync();
}
