using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.Contract;

namespace Moderato.Jobs.InMemory.Tests;

public sealed class InMemoryJobScheduler : JobSchedulerContract
{
    protected override async Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices) =>
        await InMemoryContractHost.StartAsync(configureServices);
}

public sealed class InMemoryJobContext : JobContextContract
{
    protected override async Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices) =>
        await InMemoryContractHost.StartAsync(configureServices);
}

public sealed class InMemoryRecurringJobs : RecurringJobsContract
{
    protected override async Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices) =>
        await InMemoryContractHost.StartAsync(configureServices);
}

public sealed class InMemoryDeadJobs : DeadJobsContract
{
    protected override async Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices) =>
        await InMemoryContractHost.StartAsync(configureServices);
}
