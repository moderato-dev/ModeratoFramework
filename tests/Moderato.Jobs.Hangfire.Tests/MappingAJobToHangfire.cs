using System.Reflection;
using Hangfire;
using Hangfire.Server;

namespace Moderato.Jobs.Hangfire.Tests;

/// <summary>How a Moderato job becomes a Hangfire background job: strings only, one entry point.</summary>
public sealed class MappingAJobToHangfire
{
    private static readonly JobEnvelope Envelope = new(
        "contract.probe",
        """{"key":"order-42"}""",
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["tenant-id"] = TestTenants.Acme,
            ["user-id"] = "user-7",
        },
        new DateTimeOffset(2026, 6, 1, 12, 0, 30, TimeSpan.FromHours(2)));

    [Fact]
    public void Calls_the_single_entry_point_with_strings_only()
    {
        var job = HangfireJobArguments.ToJob(Envelope, "default");

        Assert.Equal((typeof(HangfireJobRunner), nameof(HangfireJobRunner.RunAsync)), (job.Type, job.Method.Name));
        Assert.All(job.Args.Take(4), argument => Assert.IsType<string>(argument));
        Assert.Equal(
            [typeof(PerformContext), typeof(CancellationToken)],
            job.Method.GetParameters().Skip(4).Select(p => p.ParameterType));
    }

    [Fact]
    public void Reads_back_the_envelope_it_stored()
    {
        var job = HangfireJobArguments.ToJob(Envelope, "default");

        var envelope = HangfireJobArguments.ToEnvelope(
            (string)job.Args[0],
            (string)job.Args[1],
            (string)job.Args[2],
            (string)job.Args[3]);

        Assert.Equal(
            (Envelope.Name, Envelope.ArgsJson, Envelope.ScheduledFor, Envelope.ScheduledFor.Offset),
            (envelope.Name, envelope.ArgsJson, envelope.ScheduledFor, envelope.ScheduledFor.Offset));
        Assert.Equal(Envelope.Context, envelope.Context);
    }

    [Fact]
    public void Puts_the_job_in_the_queue_of_the_host()
    {
        var job = HangfireJobArguments.ToJob(Envelope, "reports");

        Assert.Equal("reports", job.Queue);
    }

    [Fact]
    public void Shows_the_job_name_on_the_dashboard()
    {
        var job = HangfireJobArguments.ToJob(Envelope, "default");

        var displayName = job.Method.GetCustomAttribute<JobDisplayNameAttribute>()!.DisplayName;

        Assert.Equal(
            "contract.probe",
            string.Format(System.Globalization.CultureInfo.InvariantCulture, displayName, [.. job.Args]));
    }

    [Fact]
    public void Turns_Hangfires_automatic_retry_off_on_the_entry_point()
    {
        var retry = typeof(HangfireJobRunner).GetMethod(
            nameof(HangfireJobRunner.RunAsync))!.GetCustomAttribute<AutomaticRetryAttribute>();

        Assert.Equal(0, retry!.Attempts);
    }
}
