using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moderato.Jobs.Contract;

namespace Moderato.Jobs.InMemory.Tests;

/// <summary>The in-memory adapter on fake time (2026-06-01 10:00:30 UTC), worker off: the contract drives it.</summary>
public sealed class InMemoryContractHost : IJobsContractHost
{
    public static readonly DateTimeOffset Start = new(2026, 6, 1, 10, 0, 30, TimeSpan.Zero);

    private readonly ServiceProvider _provider;
    private readonly FakeTimeProvider _time = new(Start);

    private InMemoryContractHost(Action<IServiceCollection> configureServices, Action<InMemoryJobsOptions>? options)
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(_time);
        configureServices(services);
        services.AddModeratoJobs(jobs => jobs.UseInMemory(o =>
        {
            o.IsWorkerEnabled = false;
            options?.Invoke(o);
        }));
        _provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public IServiceProvider Services => _provider;

    public DateTimeOffset Now => _time.GetUtcNow();

    public FakeTimeProvider Time => _time;

    public InMemoryJobs Jobs => _provider.GetRequiredService<InMemoryJobs>();

    public static async Task<InMemoryContractHost> StartAsync(
        Action<IServiceCollection> configureServices,
        Action<InMemoryJobsOptions>? options = null)
    {
        var host = new InMemoryContractHost(configureServices, options);
        foreach (var service in host._provider.GetServices<IHostedService>())
        {
            await service.StartAsync(TestContext.Current.CancellationToken);
        }

        return host;
    }

    public Task RunDueJobsAsync() => Jobs.RunDueAsync(TestContext.Current.CancellationToken);

    public Task AdvanceAsync(TimeSpan duration) =>
        Jobs.AdvanceAsync(duration, _time.Advance, TestContext.Current.CancellationToken);

    public Task SimulateDowntimeAsync(TimeSpan duration)
    {
        _time.Advance(duration);
        return Task.CompletedTask;
    }

    public Task<bool> IsDeadAsync(string jobId) => Task.FromResult(Jobs.Dead.Any(d => d.Id == jobId));

    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
