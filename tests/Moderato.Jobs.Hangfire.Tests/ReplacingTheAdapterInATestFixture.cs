using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs.InMemory;

namespace Moderato.Jobs.Hangfire.Tests;

/// <summary>
/// The host chooses the adapter in code (in-memory in Development and Testing); a test fixture that runs the production
/// adapter replaces it after the host registered its services (<c>ConfigureTestServices</c>).
/// </summary>
public sealed class ReplacingTheAdapterInATestFixture
{
    [Fact]
    public void Leaves_only_the_new_adapter_registered()
    {
        var services = new ServiceCollection();
        services.AddModeratoJobs(jobs => jobs.UseInMemory());

        services.ReplaceModeratoJobsAdapter(
            jobs => jobs.UseHangfire("jobs", hangfire => hangfire.IsServerEnabled = false));

        Assert.DoesNotContain(
            services,
            descriptor => descriptor.ServiceType == typeof(InMemoryJobs)
                || descriptor.ServiceType == typeof(InMemoryJobsOptions));
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IJobBackend));
        Assert.DoesNotContain(
            services,
            descriptor => descriptor.ImplementationFactory?.Method.ReturnType.Name == "InMemoryJobsWorker");
    }

    [Fact]
    public void Processes_the_jobs_the_way_the_new_adapter_says()
    {
        var services = new ServiceCollection();
        services.AddModeratoJobs(jobs => jobs.UseInMemory());

        services.ReplaceModeratoJobsAdapter(
            jobs => jobs.UseHangfire("jobs", hangfire => hangfire.IsServerEnabled = false));

        var processing = services.BuildServiceProvider().GetRequiredService<JobProcessing>();
        Assert.Equal((false, true), (processing.IsEnabled, processing.IsCrossProcess));
    }

    [Fact]
    public void Refuses_to_replace_an_adapter_the_host_never_chose()
    {
        var services = new ServiceCollection();

        var failure = Assert.Throws<InvalidOperationException>(
            () => services.ReplaceModeratoJobsAdapter(jobs => jobs.UseHangfire("jobs")));

        Assert.Contains("AddModeratoJobs", failure.Message, StringComparison.Ordinal);
    }
}
