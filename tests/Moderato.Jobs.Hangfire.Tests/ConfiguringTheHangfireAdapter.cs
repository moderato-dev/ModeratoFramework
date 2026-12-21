using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Jobs.Hangfire.Tests;

/// <summary>The options of the Hangfire adapter: safe defaults, invalid values refused when set.</summary>
public sealed class ConfiguringTheHangfireAdapter
{
    [Fact]
    public void Defaults_to_its_own_schema_without_installing_it_and_to_the_default_queue()
    {
        var options = new HangfireJobsOptions();

        Assert.Equal(
            ("hangfire", false, "default", true),
            (options.SchemaName, options.IsSchemaInstalledAtStart, options.Queue, options.IsServerEnabled));
        Assert.Equal(
            (TimeSpan.FromSeconds(15), TimeSpan.Zero, TimeSpan.Zero),
            (options.SchedulePollingInterval, options.QueuePollInterval, options.StopTimeout));
        Assert.Null(options.WorkerCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tells_whether_this_host_processes_the_jobs(bool isServerEnabled)
    {
        var services = new ServiceCollection();

        services.AddModeratoJobs(
            jobs => jobs.UseHangfire("jobs", options => options.IsServerEnabled = isServerEnabled));

        Assert.Equal(isServerEnabled, services.BuildServiceProvider().GetRequiredService<JobProcessing>().IsEnabled);
    }

    [Fact]
    public void Listens_to_its_own_queue_unless_told_otherwise()
    {
        var options = new HangfireJobsOptions { Queue = "reports" };

        Assert.Equal(["reports"], options.ServerQueues);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Reports")]
    [InlineData("reports queue")]
    public void Refuses_a_queue_name_Hangfire_cannot_use(string queue)
    {
        var options = new HangfireJobsOptions();

        Assert.Throws<ArgumentException>(() => options.Queue = queue);
        Assert.Throws<ArgumentException>(() => options.ServerQueues = ["default", queue]);
    }

    [Fact]
    public void Refuses_a_blank_schema_name()
    {
        Assert.Throws<ArgumentException>(() => new HangfireJobsOptions().SchemaName = " ");
    }

    [Fact]
    public void Refuses_a_worker_count_below_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HangfireJobsOptions().WorkerCount = 0);
    }

    [Fact]
    public void Refuses_a_schedule_polling_interval_of_zero()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new HangfireJobsOptions().SchedulePollingInterval = TimeSpan.Zero);
    }

    [Fact]
    public void Refuses_negative_queue_polling_and_stop_timeouts()
    {
        var options = new HangfireJobsOptions();

        Assert.Throws<ArgumentOutOfRangeException>(() => options.QueuePollInterval = TimeSpan.FromSeconds(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => options.StopTimeout = TimeSpan.FromSeconds(-1));
    }
}
