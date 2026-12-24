using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Jobs.Contract;

/// <summary>
/// What every adapter guarantees for the context: captured when scheduling, restored in a new scope when running.
/// </summary>
public abstract class JobContextContract : JobsContract
{
    [Fact]
    public async Task Restores_the_tenant_of_the_scheduling_scope()
    {
        await StartAsync();

        await EnqueueAsync("order-42", tenant: TestTenants.Acme);
        await Host.RunDueJobsAsync();

        Assert.Equal(TenantId.Parse(TestTenants.Acme, null), Assert.Single(Probe.Runs).TenantId);
    }

    [Fact]
    public async Task Runs_a_job_scheduled_in_host_scope_without_a_tenant()
    {
        await StartAsync();

        await EnqueueAsync("order-42");
        await Host.RunDueJobsAsync();

        Assert.Null(Assert.Single(Probe.Runs).TenantId);
    }

    [Fact]
    public async Task Runs_as_a_system_actor_that_keeps_who_scheduled_the_job()
    {
        await StartAsync();

        await EnqueueAsync("order-42", user: "user-7");
        await Host.RunDueJobsAsync();

        var run = Assert.Single(Probe.Runs);
        Assert.Equal(
            (null, "system:job:" + run.Context.Name, "user-7"),
            (run.UserId, run.SystemActor, run.TriggeredByUserId));
    }

    [Fact]
    public async Task Restores_the_culture_of_the_scheduling_scope()
    {
        await StartAsync();
        var (culture, uiCulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (Culture("nl-BE"), Culture("fr-BE"));
            await EnqueueAsync("order-42");
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, uiCulture);
        }

        await Host.RunDueJobsAsync();

        var run = Assert.Single(Probe.Runs);
        Assert.Equal(("nl-BE", "fr-BE"), (run.Culture, run.UICulture));
    }

    [Fact]
    public async Task Continues_the_trace_of_the_scheduling_scope()
    {
        using var source = new ActivitySource("Moderato.Jobs.Contract");
        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name is "Moderato.Jobs.Contract" or JobsTelemetry.ActivitySourceName,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        await StartAsync();

        ActivityTraceId traceId;
        using (var request = source.StartActivity("request"))
        {
            traceId = request!.TraceId;
            await EnqueueAsync("order-42");
        }

        await Host.RunDueJobsAsync();

        Assert.Equal(traceId, Assert.Single(Probe.Runs).TraceId);
    }

    [Fact]
    public async Task Restores_the_audit_scope_as_a_child_of_the_scheduling_scope()
    {
        await StartAsync();

        AuditScopeId scheduledIn;
        using (var audit = Host.Services.GetRequiredService<IAuditScopeFactory>().Begin("audit.orders.placed"))
        {
            scheduledIn = audit.Id;
            await EnqueueAsync("order-42");
        }

        await Host.RunDueJobsAsync();

        var run = Assert.Single(Probe.Runs);
        Assert.Equal(("audit.orders.placed", scheduledIn), (run.AuditKey, run.AuditParentId));
    }

    [Fact]
    public async Task Runs_every_job_in_its_own_scope()
    {
        await StartAsync();

        await EnqueueAsync("order-42");
        await EnqueueAsync("order-43");
        await Host.RunDueJobsAsync();

        Assert.NotSame(Probe.Runs[0].Scope, Probe.Runs[1].Scope);
    }

    [Fact]
    public async Task Tells_the_job_when_it_was_scheduled_for()
    {
        await StartAsync();
        var runAt = Host.Now.AddSeconds(10);

        await ScheduleAsync("reminder", runAt);
        await Host.AdvanceAsync(TimeSpan.FromSeconds(10));

        var context = Assert.Single(Probe.Runs).Context;
        Assert.Equal((runAt, "contract.probe", 1), (context.ScheduledFor, context.Name, context.Attempt));
    }
}
