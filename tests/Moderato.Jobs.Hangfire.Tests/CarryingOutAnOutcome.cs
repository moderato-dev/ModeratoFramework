using Hangfire.States;

namespace Moderato.Jobs.Hangfire.Tests;

/// <summary>
/// What the adapter makes of the executor's outcome: Hangfire's own retry is off, the runtime decides.
/// </summary>
public sealed class CarryingOutAnOutcome
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 10, 0, 30, TimeSpan.Zero);

    [Fact]
    public void Schedules_a_retry_of_the_same_job_after_the_delay_as_the_next_attempt()
    {
        var elected = JobOutcomeStates.Elect(
            JobAttemptOutcome.Retry(TimeSpan.FromSeconds(5), "System.InvalidOperationException: Flaky."),
            attempt: 1,
            Now);

        var scheduled = Assert.IsType<ScheduledState>(elected!.Value.State);
        Assert.Equal((Now.AddSeconds(5).UtcDateTime, 2), (scheduled.EnqueueAt, elected.Value.NextAttempt));
        Assert.Contains("Flaky.", scheduled.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Fails_a_dead_job_with_its_error_and_keeps_the_attempt()
    {
        var elected = JobOutcomeStates.Elect(JobAttemptOutcome.Dead("Order 42 is gone."), attempt: 3, Now);

        var failed = Assert.IsType<FailedState>(elected!.Value.State);
        Assert.Equal(("Order 42 is gone.", 3), (failed.Exception.Message, elected.Value.NextAttempt));
        Assert.Contains("3", failed.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Leaves_a_succeeded_job_succeeded()
    {
        var elected = JobOutcomeStates.Elect(JobAttemptOutcome.Succeeded, attempt: 1, Now);

        Assert.Null(elected);
    }

    [Fact]
    public void Refuses_an_interrupted_attempt_which_is_requeued_instead()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => JobOutcomeStates.Elect(JobAttemptOutcome.Interrupted, attempt: 1, Now));
    }

    [Fact]
    public void Never_schedules_a_retry_before_its_delay_although_Hangfire_keeps_whole_seconds()
    {
        var elected = JobOutcomeStates.Elect(
            JobAttemptOutcome.Retry(TimeSpan.FromSeconds(5), "Flaky."),
            attempt: 1,
            Now.AddMilliseconds(250));

        Assert.Equal(Now.AddSeconds(6).UtcDateTime, Assert.IsType<ScheduledState>(elected!.Value.State).EnqueueAt);
    }

    [Fact]
    public void Keeps_a_run_time_on_a_whole_second()
    {
        Assert.Equal(Now.AddSeconds(5).UtcDateTime, HangfireSchedule.NotBefore(Now.AddSeconds(5)));
    }

    [Fact]
    public void Schedules_a_postponed_job_again_as_the_same_attempt()
    {
        var elected = JobOutcomeStates.Elect(JobAttemptOutcome.Postponed(TimeSpan.FromSeconds(60)), attempt: 2, Now);

        var scheduled = Assert.IsType<ScheduledState>(elected!.Value.State);
        Assert.Equal((Now.AddSeconds(60).UtcDateTime, 2), (scheduled.EnqueueAt, elected.Value.NextAttempt));
    }
}
