using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Jobs.Contract;

namespace Moderato.Jobs.InMemory.Tests;

/// <summary>The background worker for local runs: polls on the registered <see cref="TimeProvider"/>.</summary>
public sealed class TheInMemoryWorker : JobsContract
{
    private readonly TaskCompletionSource<ContractRun> _ran = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private InMemoryContractHost InMemory => (InMemoryContractHost)Host;

    protected override async Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices) =>
        await InMemoryContractHost.StartAsync(configureServices, options =>
        {
            options.IsWorkerEnabled = true;
            options.PollInterval = TimeSpan.FromSeconds(2);
        });

    [Fact]
    public async Task Runs_a_due_job_at_the_next_poll()
    {
        await StartAsync();
        Probe.Script = (run, _) =>
        {
            _ran.TrySetResult(run);
            return Task.CompletedTask;
        };

        await EnqueueAsync("order-42");
        InMemory.Time.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal("order-42", (await _ran.Task.WaitAsync(Cancel)).Key);
    }

    [Fact]
    public async Task Stops_with_the_host()
    {
        await StartAsync();
        var worker = Assert.Single(Host.Services.GetServices<IHostedService>(), s => s is BackgroundService);

        await worker.StopAsync(Cancel);

        Assert.True(((BackgroundService)worker).ExecuteTask?.IsCompletedSuccessfully);
    }

    [Fact]
    public void Rejects_a_poll_interval_that_is_not_positive() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new InMemoryJobsOptions { PollInterval = TimeSpan.Zero });

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Is_a_hosted_service_next_to_the_recurring_declarations_only_when_enabled(
        bool isEnabled,
        int hostedServices)
    {
        var services = new ServiceCollection();

        services.AddModeratoJobs(jobs => jobs.UseInMemory(options => options.IsWorkerEnabled = isEnabled));

        Assert.Equal(hostedServices, services.Count(d => d.ServiceType == typeof(IHostedService)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tells_whether_this_host_processes_the_jobs(bool isEnabled)
    {
        var services = new ServiceCollection();

        services.AddModeratoJobs(jobs => jobs.UseInMemory(options => options.IsWorkerEnabled = isEnabled));

        Assert.Equal(isEnabled, services.BuildServiceProvider().GetRequiredService<JobProcessing>().IsEnabled);
    }
}
