using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Jobs.Abstractions;
using Moderato.Jobs.Tests.Fixtures;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Jobs.Tests;

public sealed class ApplyingRecurringDeclarations
{
    private static void Shop(ModuleJobsBuilder jobs) => jobs
        .AddJob<NightlyCleanupJob>()
        .AddJob<RecalculatePricesJob>()
        .AddRecurring(
            "shop.nightly-cleanup",
            new NightlyCleanupArgs(100),
            JobSchedule.Cron("0 3 * * *"),
            "Europe/Brussels",
            RecurringScope.Host)
        .AddRecurring(
            "shop.recalculate-prices",
            new RecalculatePricesArgs(),
            JobSchedule.Every(TimeSpan.FromMinutes(5)),
            "Etc/UTC",
            RecurringScope.PerTenant);

    [Fact]
    public async Task Adds_every_declared_recurring_job_to_the_adapter_at_start()
    {
        await using var host = JobsTestHost.Create(Shop);

        await host.StartAsync();

        Assert.Equal(
            [
                new RecurringJobDefinition(
                    "shop.nightly-cleanup",
                    "shop.nightly-cleanup",
                    """{"batchSize":100}""",
                    "0 3 * * *",
                    "Europe/Brussels",
                    RecurringScope.Host),
                new RecurringJobDefinition(
                    "shop.recalculate-prices",
                    "shop.recalculate-prices",
                    "{}",
                    "*/5 * * * *",
                    "Etc/UTC",
                    RecurringScope.PerTenant),
            ],
            host.Backend.Recurring.Values.OrderBy(d => d.Id, StringComparer.Ordinal));
    }

    [Fact]
    public async Task Updates_a_declared_recurring_job_the_adapter_already_has()
    {
        await using var host = JobsTestHost.Create(Shop);
        host.Backend.Recurring["shop.nightly-cleanup"] = new RecurringJobDefinition(
            "shop.nightly-cleanup",
            "shop.nightly-cleanup",
            """{"batchSize":5}""",
            "0 4 * * *",
            "Etc/UTC",
            RecurringScope.Host);

        await host.StartAsync();

        Assert.Equal("0 3 * * *", host.Backend.Recurring["shop.nightly-cleanup"].Cron);
        Assert.Empty(host.Backend.Removed);
    }

    [Fact]
    public async Task Removes_recurring_jobs_of_its_modules_that_are_no_longer_declared()
    {
        await using var host = JobsTestHost.Create(Shop);
        host.Backend.Recurring["shop.old-report"] = new RecurringJobDefinition(
            "shop.old-report",
            "shop.old-report",
            "{}",
            "0 1 * * *",
            "Etc/UTC",
            RecurringScope.Host);

        await host.StartAsync();

        Assert.Equal(["shop.old-report"], host.Backend.Removed);
    }

    [Fact]
    public async Task Keeps_recurring_jobs_of_modules_without_jobs_in_this_host()
    {
        await using var host = JobsTestHost.Create(Shop);
        host.Backend.Recurring["billing.invoice-run"] = new RecurringJobDefinition(
            "billing.invoice-run",
            "billing.invoice-run",
            "{}",
            "0 1 * * *",
            "Etc/UTC",
            RecurringScope.Host);

        await host.StartAsync();

        Assert.Contains("billing.invoice-run", host.Backend.Recurring.Keys);
    }

    [Fact]
    public async Task Fails_to_start_when_a_per_tenant_job_has_no_tenant_catalog()
    {
        await using var host = JobsTestHost.Create(Shop, services: services => services.RemoveAll<ITenantCatalog>());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(host.StartAsync);

        Assert.Contains(nameof(ITenantCatalog), exception.Message, StringComparison.Ordinal);
    }
}
