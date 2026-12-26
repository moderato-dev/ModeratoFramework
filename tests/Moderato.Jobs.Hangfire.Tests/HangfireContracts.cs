using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.Contract;
using Moderato.Jobs.Hangfire.Tests.Fixtures;

namespace Moderato.Jobs.Hangfire.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class HangfireJobScheduler(
    HangfireDatabase database
) : JobSchedulerContract,
    IClassFixture<HangfireDatabase>
{
    protected override async Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices) =>
        await HangfireContractHost.StartAsync(database, configureServices);
}

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class HangfireJobContext(
    HangfireDatabase database
) : JobContextContract,
    IClassFixture<HangfireDatabase>
{
    protected override async Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices) =>
        await HangfireContractHost.StartAsync(database, configureServices);
}

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class HangfireRecurringJobs(
    HangfireDatabase database
) : RecurringJobsContract,
    IClassFixture<HangfireDatabase>
{
    protected override async Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices) =>
        await HangfireContractHost.StartAsync(database, configureServices);
}

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class HangfireDeadJobs(
    HangfireDatabase database
) : DeadJobsContract,
    IClassFixture<HangfireDatabase>
{
    protected override async Task<IJobsContractHost> StartHostAsync(Action<IServiceCollection> configureServices) =>
        await HangfireContractHost.StartAsync(database, configureServices);
}
