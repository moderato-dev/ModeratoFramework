using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Jobs.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Jobs.Contract;

/// <summary>
/// What every adapter guarantees for recurring jobs: occurrences, misfire, per-tenant fan-out, no overlap, updates.
/// </summary>
public abstract class RecurringJobsContract : JobsContract
{
    private const string HostTick = "contract.host-tick";
    private const string TenantTick = "contract.tenant-tick";

    private static readonly JobSchedule EveryMinute = JobSchedule.Every(TimeSpan.FromMinutes(1));

    private Task StartWithHostTickAsync() =>
        StartAsync(
            jobs => jobs.AddRecurring(HostTick, new HostTickArgs(), EveryMinute, "Etc/UTC", RecurringScope.Host));

    private Task StartWithTenantTickAsync() =>
        StartAsync(
            jobs => jobs.AddRecurring(
                TenantTick,
                new TenantTickArgs(),
                EveryMinute,
                "Etc/UTC",
                RecurringScope.PerTenant));

    [Fact]
    public async Task Runs_a_declared_recurring_job_in_host_scope_at_every_occurrence()
    {
        await StartWithHostTickAsync();

        await Host.AdvanceAsync(TimeSpan.FromMinutes(3));

        var runs = Probe.RunsOf(HostTick);
        Assert.Equal(3, runs.Count);
        Assert.All(runs, run => Assert.Null(run.TenantId));
        Assert.All(runs, run => Assert.Equal(0, run.Context.ScheduledFor.Second));
    }

    [Fact]
    public async Task Runs_occurrences_missed_during_downtime_once()
    {
        await StartWithHostTickAsync();

        await Host.SimulateDowntimeAsync(TimeSpan.FromMinutes(10));
        await Host.RunDueJobsAsync();

        Assert.Single(Probe.RunsOf(HostTick));
    }

    [Fact]
    public async Task Runs_a_per_tenant_job_once_per_tenant_with_that_tenant()
    {
        await StartWithTenantTickAsync();

        await Host.AdvanceAsync(TimeSpan.FromMinutes(1));

        Assert.Equal(
            [TestTenants.Acme, TestTenants.Globex],
            Probe.RunsOf(TenantTick).Select(r => r.TenantId?.ToString()).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Runs_a_per_tenant_job_for_a_tenant_added_later()
    {
        await StartWithTenantTickAsync();
        await Host.AdvanceAsync(TimeSpan.FromMinutes(1));

        Tenants.Add(TestTenants.Initech);
        await Host.AdvanceAsync(TimeSpan.FromMinutes(1));

        Assert.Single(Probe.RunsOf(TenantTick), r => r.TenantId == TenantId.Parse(TestTenants.Initech, null));
    }

    [Fact]
    public async Task Keeps_running_the_other_tenants_when_one_tenant_fails()
    {
        await StartWithTenantTickAsync();
        Probe.Script = (run, _) => run.TenantId == TenantId.Parse(TestTenants.Acme, null)
            ? throw new InvalidOperationException("Acme database down.")
            : Task.CompletedTask;

        await Host.AdvanceAsync(TimeSpan.FromMinutes(1));

        var runs = Probe.RunsOf(TenantTick);
        Assert.Single(runs, r => r.TenantId == TenantId.Parse(TestTenants.Globex, null));
        Assert.Contains(runs, r => r.TenantId == TenantId.Parse(TestTenants.Acme, null) && r.Context.Attempt == 2);
    }

    [Fact]
    public async Task Never_overlaps_executions_of_the_same_recurring_job_and_tenant()
    {
        var started = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        await StartWithHostTickAsync();
        Probe.Script = async (_, _) =>
        {
            if (Probe.RunsOf(HostTick).Count == 1)
            {
                started.SetResult();
                await release.Task;
            }
        };

        var firstOccurrence = Host.AdvanceAsync(TimeSpan.FromMinutes(1));
        await started.Task.WaitAsync(Cancel);
        await Host.AdvanceAsync(TimeSpan.FromMinutes(3));
        var runsWhileRunning = Probe.RunsOf(HostTick).Count;
        release.SetResult();
        await firstOccurrence;
        await Host.AdvanceAsync(TimeSpan.FromMinutes(1));

        Assert.Equal(1, runsWhileRunning);
        Assert.Equal(2, Probe.RunsOf(HostTick).Count);
    }

    [Fact]
    public async Task Follows_the_new_schedule_after_an_update()
    {
        await StartWithHostTickAsync();

        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IRecurringJobs>()
            .AddOrUpdateAsync(
                HostTick,
                new HostTickArgs(),
                JobSchedule.Every(TimeSpan.FromMinutes(2)),
                "Etc/UTC",
                RecurringScope.Host,
                Cancel);
        await Host.AdvanceAsync(TimeSpan.FromMinutes(2));

        Assert.Single(Probe.RunsOf(HostTick));
    }

    [Fact]
    public async Task Runs_a_schedule_a_user_added_as_the_job_itself_triggered_by_that_user()
    {
        await StartWithHostTickAsync();
        await using (var request = Host.Services.CreateAsyncScope())
        {
            request.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set("user-7");
            await request.ServiceProvider.GetRequiredService<IRecurringJobs>().AddOrUpdateAsync(
                HostTick,
                new HostTickArgs(),
                EveryMinute,
                "Etc/UTC",
                RecurringScope.Host,
                Cancel);
        }

        await Host.AdvanceAsync(TimeSpan.FromMinutes(1));

        var run = Assert.Single(Probe.RunsOf(HostTick));
        Assert.Equal(
            (null, "system:job:" + HostTick, "user-7"),
            (run.UserId, run.SystemActor, run.TriggeredByUserId));
    }

    [Fact]
    public async Task Stops_running_a_removed_recurring_job()
    {
        await StartWithHostTickAsync();

        await using var scope = Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IRecurringJobs>().RemoveAsync(HostTick, Cancel);
        await Host.AdvanceAsync(TimeSpan.FromMinutes(3));

        Assert.Empty(Probe.RunsOf(HostTick));
    }
}
