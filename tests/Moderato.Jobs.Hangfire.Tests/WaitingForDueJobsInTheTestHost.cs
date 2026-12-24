using Hangfire.States;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.Contract;
using Moderato.Jobs.Hangfire.Tests.Fixtures;

namespace Moderato.Jobs.Hangfire.Tests;

/// <summary>Which running jobs <see cref="HangfireContractHost.RunDueJobsAsync"/> waits for.</summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class WaitingForDueJobsInTheTestHost(
    HangfireDatabase database
) : JobsContract,
    IClassFixture<HangfireDatabase>
{
    private readonly TaskCompletionSource _started = new();
    private readonly TaskCompletionSource _release = new();
    private Action<IServiceCollection> _configureServices = _ => { };
    private bool _isServerEnabled = true;

    [Fact]
    public async Task Waits_for_a_job_its_own_server_already_started()
    {
        await StartAsync();
        HoldJobsOf(Host);
        await EnqueueAsync("order-42");
        await _started.Task.WaitAsync(Cancel);

        var running = Host.RunDueJobsAsync();

        await Assert.ThrowsAsync<TimeoutException>(() => running.WaitAsync(TimeSpan.FromSeconds(1), Cancel));
        _release.SetResult();
        await running;
    }

    [Fact]
    public async Task Does_not_wait_for_a_job_another_server_already_started()
    {
        _isServerEnabled = false;
        await StartAsync();
        var storage = ((HangfireContractHost)Host).Storage.Storage;
        await using var other = await HangfireContractHost.StartAsync(database.ConnectionString, _configureServices);
        HoldJobsOf(other);
        var jobId = await EnqueueAsync("order-42");
        await _started.Task.WaitAsync(Cancel);

        await Host.RunDueJobsAsync();

        using var connection = storage.GetConnection();
        var state = connection.GetStateData(jobId).Name;
        _release.SetResult();
        Assert.Equal(ProcessingState.StateName, state);
    }

    protected override async Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices)
    {
        _configureServices = configureServices;
        return await HangfireContractHost.StartAsync(
            database,
            configureServices,
            o => o.IsServerEnabled = _isServerEnabled);
    }

    private void HoldJobsOf(IJobsContractHost host) =>
        host.Services.GetRequiredService<ContractProbe>().Script = async (_, cancellationToken) =>
        {
            _started.SetResult();
            await _release.Task.WaitAsync(cancellationToken);
        };
}
