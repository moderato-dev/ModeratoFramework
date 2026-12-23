using System.Net;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Http.Tests;

/// <summary>
/// Fake time drives every timeout, the backoff and the circuit: the attempt timeouts below are minutes long, so a
/// real-clock timer would never fire within the test.
/// </summary>
public sealed class TimingOutAndBreaking
{
    private static readonly TimeSpan AttemptTimeout = TimeSpan.FromMinutes(10);

    [Fact]
    public async Task An_attempt_that_hangs_is_cancelled_at_the_attempt_timeout_and_retried()
    {
        await using var outbound = await Outbound.StartAsync(options =>
        {
            options.AttemptTimeout = AttemptTimeout;
            options.CircuitBreakerSamplingDuration = AttemptTimeout * 2;
            options.TotalTimeout = TimeSpan.FromHours(1);
        });
        outbound.Network.ThenHang().Then(HttpStatusCode.OK);

        var response = await outbound.RunAsync(
            outbound.Client.Http.GetAsync(new Uri("orders", UriKind.Relative), TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, outbound.Network.Attempts);
    }

    [Fact]
    public async Task The_retry_after_an_attempt_timeout_succeeds_however_slowly_the_machine_runs_the_pipeline()
    {
        await using var outbound = await Outbound.StartAsync(
            options =>
            {
                options.AttemptTimeout = AttemptTimeout;
                options.CircuitBreakerSamplingDuration = AttemptTimeout * 2;
                options.TotalTimeout = TimeSpan.FromHours(1);
            },
            client => client.AddHttpMessageHandler(() => new SlowToFailHandler()));
        outbound.Network.ThenHang().Then(HttpStatusCode.OK);

        var response = await outbound.RunAsync(
            outbound.Client.Http.GetAsync(new Uri("orders", UriKind.Relative), TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, outbound.Network.Attempts);
    }

    [Fact]
    public async Task A_timed_out_attempt_of_a_call_without_a_key_is_not_retried_and_surfaces_as_a_TimeoutException()
    {
        await using var outbound = await Outbound.StartAsync(options =>
        {
            options.AttemptTimeout = AttemptTimeout;
            options.CircuitBreakerSamplingDuration = AttemptTimeout * 2;
            options.TotalTimeout = TimeSpan.FromHours(1);
        });
        outbound.Network.ThenHang().Then(HttpStatusCode.OK);

        await Assert.ThrowsAsync<TimeoutException>(() =>
            outbound.RunAsync(
                outbound.Client.Http.PostAsync(
                    new Uri("orders", UriKind.Relative),
                    content: null,
                    TestContext.Current.CancellationToken)));

        Assert.Equal(1, outbound.Network.Attempts);
    }

    [Fact]
    public async Task The_total_timeout_ends_a_call_whose_attempts_never_answer_before_its_retries_run_out()
    {
        await using var outbound = await Outbound.StartAsync(options =>
        {
            options.AttemptTimeout = TimeSpan.FromSeconds(2);
            options.TotalTimeout = TimeSpan.FromSeconds(5);
            options.MaxRetryAttempts = 10;
        });
        outbound.Network.OtherwiseHang();

        await Assert.ThrowsAsync<TimeoutException>(() =>
            outbound.RunAsync(
                outbound.Client.Http.GetAsync(
                    new Uri("orders", UriKind.Relative),
                    TestContext.Current.CancellationToken)));

        // Without the total timeout all 11 attempts run. Not an exact count: the clock moves while the pipeline starts
        // the next attempt.
        Assert.InRange(outbound.Network.Attempts, 1, 10);
    }

    [Fact]
    public async Task After_enough_failures_the_circuit_opens_and_calls_fail_fast_without_reaching_the_network()
    {
        await using var outbound = await Outbound.StartAsync(options =>
        {
            options.MaxRetryAttempts = 0;
            options.CircuitBreakerMinimumThroughput = 4;
            options.CircuitBreakerFailureRatio = 0.5;
        });
        outbound.Network.Otherwise(HttpStatusCode.ServiceUnavailable);
        for (var call = 0; call < 4; call++)
            await outbound.RunAsync(
                outbound.Client.Http.GetAsync(
                    new Uri("orders", UriKind.Relative),
                    TestContext.Current.CancellationToken));

        var open = await Assert.ThrowsAsync<OutboundCircuitOpenException>(() =>
            outbound.RunAsync(
                outbound.Client.Http.GetAsync(
                    new Uri("orders", UriKind.Relative),
                    TestContext.Current.CancellationToken)));

        Assert.IsAssignableFrom<HttpRequestException>(open);
        Assert.Equal(4, outbound.Network.Attempts);
    }

    [Fact]
    public async Task The_circuit_closes_again_after_the_break_when_a_probe_succeeds()
    {
        await using var outbound = await Outbound.StartAsync(options =>
        {
            options.MaxRetryAttempts = 0;
            options.CircuitBreakerMinimumThroughput = 2;
            options.CircuitBreakerBreakDuration = TimeSpan.FromSeconds(15);
        });
        outbound.Network.Then(HttpStatusCode.ServiceUnavailable).Then(HttpStatusCode.ServiceUnavailable).Otherwise(
            HttpStatusCode.OK);
        await outbound.RunAsync(
            outbound.Client.Http.GetAsync(new Uri("orders", UriKind.Relative), TestContext.Current.CancellationToken));
        await outbound.RunAsync(
            outbound.Client.Http.GetAsync(new Uri("orders", UriKind.Relative), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<OutboundCircuitOpenException>(
            () => outbound.Client.Http.GetAsync(
                new Uri("orders", UriKind.Relative),
                TestContext.Current.CancellationToken));

        outbound.Time.Advance(TimeSpan.FromSeconds(16));
        var response = await outbound.RunAsync(
            outbound.Client.Http.GetAsync(new Uri("orders", UriKind.Relative), TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>Takes real time to pass a failed attempt on, as a first (cold) run of the pipeline does.</summary>
    private sealed class SlowToFailHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            try
            {
                return await base.SendAsync(request, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None);
                throw;
            }
        }
    }
}
