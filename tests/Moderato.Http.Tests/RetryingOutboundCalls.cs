using System.Net;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Http.Tests;

public sealed class RetryingOutboundCalls
{
    private static HttpRequestMessage Request(HttpMethod method) => new(method, new Uri("orders", UriKind.Relative));

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    [InlineData("OPTIONS")]
    public async Task An_idempotent_method_is_retried_after_a_transient_failure(string method)
    {
        using var request = Request(new HttpMethod(method));
        await using var outbound = await Outbound.StartAsync();
        outbound.Network.Then(HttpStatusCode.ServiceUnavailable).Then(HttpStatusCode.OK);

        var response = await outbound.RunAsync(
            outbound.Client.Http.SendAsync(request, TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, outbound.Network.Attempts);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PATCH")]
    public async Task A_non_idempotent_method_is_not_retried(string method)
    {
        using var request = Request(new HttpMethod(method));
        await using var outbound = await Outbound.StartAsync();
        outbound.Network.Then(HttpStatusCode.ServiceUnavailable).Then(HttpStatusCode.OK);

        var response = await outbound.RunAsync(
            outbound.Client.Http.SendAsync(request, TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(1, outbound.Network.Attempts);
    }

    [Fact]
    public async Task A_non_idempotent_call_with_an_idempotency_key_is_retried_with_the_same_key()
    {
        await using var outbound = await Outbound.StartAsync();
        outbound.Network.Then(HttpStatusCode.BadGateway).Then(HttpStatusCode.OK);
        using var request = Request(HttpMethod.Post);
        request.WithIdempotencyKey("order-42");

        var response = await outbound.RunAsync(
            outbound.Client.Http.SendAsync(request, TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, outbound.Network.Attempts);
        Assert.All(outbound.Network.Headers, headers => Assert.Equal("order-42", headers["Idempotency-Key"]));
    }

    [Fact]
    public async Task A_client_can_add_one_key_per_unsafe_call_so_it_becomes_retryable()
    {
        await using var outbound = await Outbound.StartAsync(options => options.IsIdempotencyKeyAdded = true);
        outbound.Network.Then(HttpStatusCode.ServiceUnavailable).Then(HttpStatusCode.OK);

        using var request = Request(HttpMethod.Post);
        var response = await outbound.RunAsync(
            outbound.Client.Http.SendAsync(request, TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, outbound.Network.Attempts);
        Assert.Equal(outbound.Network.Headers[0]["Idempotency-Key"], outbound.Network.Headers[1]["Idempotency-Key"]);
    }

    [Fact]
    public async Task A_key_the_caller_set_is_kept_when_the_client_adds_keys()
    {
        await using var outbound = await Outbound.StartAsync(options => options.IsIdempotencyKeyAdded = true);
        using var request = Request(HttpMethod.Post);
        request.WithIdempotencyKey("mine");

        await outbound.RunAsync(outbound.Client.Http.SendAsync(request, TestContext.Current.CancellationToken));

        Assert.Equal("mine", outbound.Network.Headers.Single()["Idempotency-Key"]);
    }

    [Fact]
    public async Task A_functional_failure_is_returned_at_once()
    {
        await using var outbound = await Outbound.StartAsync();
        outbound.Network.Then(HttpStatusCode.NotFound);

        var response = await outbound.RunAsync(
            outbound.Client.Http.GetAsync(
                new Uri("orders/9", UriKind.Relative),
                TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(1, outbound.Network.Attempts);
    }

    [Fact]
    public async Task A_dropped_connection_is_retried_for_an_idempotent_call()
    {
        await using var outbound = await Outbound.StartAsync();
        outbound.Network.ThenThrow(new HttpRequestException("connection reset")).Then(HttpStatusCode.OK);

        var response = await outbound.RunAsync(
            outbound.Client.Http.GetAsync(new Uri("orders", UriKind.Relative), TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, outbound.Network.Attempts);
    }

    [Fact]
    public async Task A_dropped_connection_is_not_retried_for_a_call_without_a_key()
    {
        await using var outbound = await Outbound.StartAsync();
        outbound.Network.ThenThrow(new HttpRequestException("connection reset")).Then(HttpStatusCode.OK);

        using var request = Request(HttpMethod.Post);
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            outbound.RunAsync(outbound.Client.Http.SendAsync(request, TestContext.Current.CancellationToken)));

        Assert.Equal(1, outbound.Network.Attempts);
    }

    [Fact]
    public async Task The_retries_stop_after_the_configured_maximum_and_the_last_answer_is_returned()
    {
        await using var outbound = await Outbound.StartAsync(options => options.MaxRetryAttempts = 2);
        outbound.Network.Otherwise(HttpStatusCode.ServiceUnavailable);

        var response = await outbound.RunAsync(
            outbound.Client.Http.GetAsync(new Uri("orders", UriKind.Relative), TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(3, outbound.Network.Attempts);
    }

    [Fact]
    public async Task A_retry_waits_for_its_backoff_on_the_clock_it_is_given()
    {
        await using var outbound = await Outbound.StartAsync(options => options.RetryDelay = TimeSpan.FromSeconds(4));
        outbound.Network.Then(HttpStatusCode.ServiceUnavailable).Then(HttpStatusCode.OK);

        var call = outbound.Client.Http.GetAsync(
            new Uri("orders", UriKind.Relative),
            TestContext.Current.CancellationToken);
        for (var turn = 0; turn < 50; turn++)
            await Task.Yield();
        Assert.Equal(1, outbound.Network.Attempts);
        Assert.False(call.IsCompleted);

        await outbound.RunAsync(call);
        Assert.Equal(2, outbound.Network.Attempts);
    }

    [Fact]
    public async Task Every_retry_waits_before_it_is_sent()
    {
        await using var outbound = await Outbound.StartAsync(options =>
        {
            options.RetryDelay = TimeSpan.FromSeconds(1);
            options.MaxRetryAttempts = 3;
        });
        var moments = new List<DateTimeOffset>();
        outbound.Network.Otherwise(HttpStatusCode.ServiceUnavailable);
        var watch = outbound.Services.GetRequiredService<TimeProvider>();

        var call = outbound.Client.Http.GetAsync(
            new Uri("orders", UriKind.Relative),
            TestContext.Current.CancellationToken);
        var seen = 0;
        for (var step = 0; step < 100_000 && !call.IsCompleted; step++)
        {
            outbound.Time.Advance(TimeSpan.FromMilliseconds(50));
            await Task.Yield();
            if (outbound.Network.Attempts > seen)
            {
                seen = outbound.Network.Attempts;
                moments.Add(watch.GetUtcNow());
            }
        }

        var gaps = moments.Zip(moments.Skip(1), (first, second) => second - first).ToArray();
        Assert.Equal(3, gaps.Length);
        Assert.All(gaps, gap => Assert.True(gap > TimeSpan.Zero));
        Assert.True(gaps.Sum(gap => gap.TotalSeconds) > 1, "three jittered waits add up to more than the base delay");
    }
}
