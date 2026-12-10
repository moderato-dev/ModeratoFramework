using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Jobs.Abstractions;
using Moderato.Jobs.Tests.Fixtures;

namespace Moderato.Jobs.Tests;

public sealed class RegisteringJobs
{
    private static readonly CancellationToken Cancel = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Finds_the_job_of_a_module_by_its_arguments_type()
    {
        await using var host = JobsTestHost.Create(jobs => jobs.AddJob<SendReceiptJob, SendReceiptArgs>("shop.send-receipt"));

        await host.InScopeAsync(scheduler => scheduler.EnqueueAsync(new SendReceiptArgs(new OrderId(42)), Cancel));

        Assert.Equal("shop.send-receipt", Assert.Single(host.Backend.Enqueued).Envelope.Name);
    }

    [Fact]
    public void Registers_the_job_class_as_scoped()
    {
        var services = JobsTestHost.Services(jobs => jobs.AddJob<SendReceiptJob, SendReceiptArgs>("shop.send-receipt"));

        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, d => d.ServiceType == typeof(SendReceiptJob)).Lifetime);
    }

    [Theory]
    [InlineData("orders.send-receipt")]
    [InlineData("send-receipt")]
    [InlineData("shop.SendReceipt")]
    [InlineData("shop.send_receipt")]
    [InlineData("shop.-send")]
    [InlineData("shop.")]
    public void Rejects_a_job_name_that_is_not_the_module_name_and_a_kebab_case_name(string name) =>
        Assert.Throws<ArgumentException>(() => JobsTestHost.Services(jobs => jobs.AddJob<SendReceiptJob, SendReceiptArgs>(name)));

    [Fact]
    public void Rejects_a_module_name_that_is_not_camel_case() =>
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddJobs("Shop", _ => { }));

    [Fact]
    public void Rejects_the_jobs_of_a_module_added_twice()
    {
        var services = JobsTestHost.Services(_ => { });

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddJobs("shop", _ => { }));

        Assert.Contains("shop", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_a_job_name_registered_twice() =>
        Assert.Throws<InvalidOperationException>(() => JobsTestHost.Services(jobs => jobs
            .AddJob<SendReceiptJob, SendReceiptArgs>("shop.send-receipt")
            .AddJob<NightlyCleanupJob, NightlyCleanupArgs>("shop.send-receipt")));

    [Fact]
    public void Rejects_a_second_job_for_the_same_arguments_type_in_another_module()
    {
        var services = JobsTestHost.Services(jobs => jobs.AddJob<SendReceiptJob, SendReceiptArgs>("shop.send-receipt"));

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddJobs("billing", jobs => jobs.AddJob<SendReceiptJob, SendReceiptArgs>("billing.send-receipt")));

        Assert.Contains(nameof(SendReceiptArgs), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_a_recurring_job_whose_arguments_have_no_job_in_the_module() =>
        Assert.Throws<InvalidOperationException>(() => JobsTestHost.Services(jobs => jobs
            .AddRecurring("shop.nightly-cleanup", new NightlyCleanupArgs(100), JobSchedule.Cron("0 3 * * *"), "Europe/Brussels", RecurringScope.Host)));

    [Fact]
    public void Rejects_a_recurring_job_in_an_unknown_time_zone() =>
        Assert.Throws<ArgumentException>(() => JobsTestHost.Services(jobs => jobs
            .AddJob<NightlyCleanupJob, NightlyCleanupArgs>("shop.nightly-cleanup")
            .AddRecurring("shop.nightly-cleanup", new NightlyCleanupArgs(100), JobSchedule.Cron("0 3 * * *"), "Mars/Olympus", RecurringScope.Host)));

    [Fact]
    public void Rejects_a_windows_time_zone_id_so_the_schedule_means_the_same_on_every_os() =>
        Assert.Throws<ArgumentException>(() => JobsTestHost.Services(jobs => jobs
            .AddJob<NightlyCleanupJob, NightlyCleanupArgs>("shop.nightly-cleanup")
            .AddRecurring("shop.nightly-cleanup", new NightlyCleanupArgs(100), JobSchedule.Cron("0 3 * * *"), "Romance Standard Time", RecurringScope.Host)));

    [Fact]
    public void Rejects_a_recurring_job_id_declared_twice() =>
        Assert.Throws<InvalidOperationException>(() => JobsTestHost.Services(jobs => jobs
            .AddJob<NightlyCleanupJob, NightlyCleanupArgs>("shop.nightly-cleanup")
            .AddRecurring("shop.nightly-cleanup", new NightlyCleanupArgs(100), JobSchedule.Cron("0 3 * * *"), "Etc/UTC", RecurringScope.Host)
            .AddRecurring("shop.nightly-cleanup", new NightlyCleanupArgs(5), JobSchedule.Cron("0 4 * * *"), "Etc/UTC", RecurringScope.Host)));

    [Fact]
    public void Rejects_a_recurring_job_id_outside_the_module() =>
        Assert.Throws<ArgumentException>(() => JobsTestHost.Services(jobs => jobs
            .AddJob<NightlyCleanupJob, NightlyCleanupArgs>("shop.nightly-cleanup")
            .AddRecurring("billing.nightly-cleanup", new NightlyCleanupArgs(100), JobSchedule.Cron("0 3 * * *"), "Etc/UTC", RecurringScope.Host)));

    [Fact]
    public void Requires_an_adapter()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddModeratoJobs(_ => { }));

        Assert.Contains("UseInMemory", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_a_second_adapter_for_the_same_host() =>
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddModeratoJobs(jobs => jobs
            .UseAdapter("First", _ => { })
            .UseAdapter("Second", _ => { })));

    [Fact]
    public void Rejects_the_runtime_added_twice()
    {
        var services = JobsTestHost.Services(_ => { });

        Assert.Throws<InvalidOperationException>(() => services.AddModeratoJobs(jobs => jobs.UseAdapter("Other", _ => { })));
    }

    [Fact]
    public void Adds_the_runtime_from_the_host_builder()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

        builder.AddModeratoJobs(jobs => jobs.UseAdapter("Recording", adapter => adapter
            .AddSingleton<IJobBackend, RecordingBackend>()
            .AddSingleton<IRecurringJobBackend, RecordingBackend>()));

        Assert.Contains(builder.Services, d => d.ServiceType == typeof(IJobScheduler));
    }
}
