namespace Moderato.Jobs.Abstractions.Tests;

public sealed class ARetryPolicy
{
    private static readonly JobRetryPolicy WithoutJitter = JobRetryPolicy.Default with { Jitter = 0 };

    [Fact]
    public void Defaults_to_ten_attempts_with_exponential_backoff_from_thirty_seconds_up_to_an_hour()
    {
        var policy = JobRetryPolicy.Default;

        Assert.Equal(10, policy.MaxAttempts);
        Assert.Equal(TimeSpan.FromSeconds(30), policy.InitialDelay);
        Assert.Equal(2, policy.BackoffFactor);
        Assert.Equal(TimeSpan.FromHours(1), policy.MaxDelay);
        Assert.Equal(0.2, policy.Jitter);
    }

    [Theory]
    [InlineData(1, 30)]
    [InlineData(2, 60)]
    [InlineData(3, 120)]
    [InlineData(7, 1920)]
    [InlineData(8, 3600)]
    [InlineData(9, 3600)]
    public void Doubles_the_delay_after_each_failed_attempt_up_to_the_maximum(int failedAttempt, int expectedSeconds) =>
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), WithoutJitter.GetRetryDelay(failedAttempt, random: 0.9));

    [Theory]
    [InlineData(0.0, 24)]
    [InlineData(0.5, 30)]
    [InlineData(0.75, 33)]
    public void Spreads_the_delay_by_the_jitter_around_the_backoff(double random, int expectedSeconds) =>
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), JobRetryPolicy.Default.GetRetryDelay(1, random));

    [Fact]
    public void Never_exceeds_the_maximum_delay_with_jitter() =>
        Assert.Equal(TimeSpan.FromHours(1), JobRetryPolicy.Default.GetRetryDelay(12, random: 0.999));

    [Fact]
    public void None_runs_a_job_once() =>
        Assert.Equal(1, JobRetryPolicy.None.MaxAttempts);

    [Fact]
    public void Rejects_less_than_one_attempt() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => JobRetryPolicy.Default with { MaxAttempts = 0 });

    [Fact]
    public void Rejects_a_negative_delay() =>
        Assert.Throws<ArgumentOutOfRangeException>(
            () => JobRetryPolicy.Default with { InitialDelay = TimeSpan.FromSeconds(-1) });

    [Fact]
    public void Rejects_a_backoff_factor_below_one() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => JobRetryPolicy.Default with { BackoffFactor = 0.5 });

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Rejects_a_jitter_outside_zero_to_one(double jitter) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => JobRetryPolicy.Default with { Jitter = jitter });

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Rejects_a_failed_attempt_number_below_one(int failedAttempt) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => JobRetryPolicy.Default.GetRetryDelay(failedAttempt, 0.5));

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.0)]
    public void Rejects_a_random_value_outside_zero_inclusive_to_one_exclusive(double random) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => JobRetryPolicy.Default.GetRetryDelay(1, random));
}
