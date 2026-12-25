using System.Diagnostics;
using Moderato.Context;

namespace Moderato.Http.Tests;

public sealed class ControllingWhatLeavesTheProcess
{
    private sealed class FixedContext : IContextPropagator
    {
        public IReadOnlyDictionary<string, string> Capture() => new Dictionary<string, string>
        {
            [ContextHeaders.TraceParent] = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01",
            [ContextHeaders.UserId] = "user-7",
            [ContextHeaders.SystemActor] = "system:job:shop.export",
            [ContextHeaders.TriggeredByUserId] = "user-8",
            [ContextHeaders.TenantId] = TestTenants.Acme,
            [ContextHeaders.Culture] = "nl-BE",
        };

        public IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope) =>
            throw new NotSupportedException();
    }

    [Fact]
    public async Task A_third_party_never_receives_user_tenant_or_culture_even_when_the_adapter_added_them()
    {
        await using var outbound = await Outbound.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("orders", UriKind.Relative));
        request.WithContext(new FixedContext());
        request.Headers.Add("baggage", "tenant=acme");

        await outbound.Client.Http.SendAsync(request, TestContext.Current.CancellationToken);

        var sent = outbound.Network.Headers.Single();
        Assert.DoesNotContain(ContextHeaders.UserId, sent.Keys);
        Assert.DoesNotContain(ContextHeaders.SystemActor, sent.Keys);
        Assert.DoesNotContain(ContextHeaders.TriggeredByUserId, sent.Keys);
        Assert.DoesNotContain(ContextHeaders.TenantId, sent.Keys);
        Assert.DoesNotContain(ContextHeaders.Culture, sent.Keys);
        Assert.DoesNotContain("baggage", sent.Keys);
    }

    [Fact]
    public async Task An_internal_client_sends_the_context_the_adapter_captured()
    {
        await using var outbound = await Outbound.StartAsync(options => options.IsContextPropagated = true);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("orders", UriKind.Relative));
        request.WithContext(new FixedContext());

        await outbound.Client.Http.SendAsync(request, TestContext.Current.CancellationToken);

        var sent = outbound.Network.Headers.Single();
        Assert.Equal("user-7", sent[ContextHeaders.UserId]);
        Assert.Equal(TestTenants.Acme, sent[ContextHeaders.TenantId]);
        Assert.Equal("nl-BE", sent[ContextHeaders.Culture]);
    }

    [Fact]
    public async Task The_trace_headers_are_left_to_HttpClient_so_the_context_never_writes_them()
    {
        await using var outbound = await Outbound.StartAsync(options => options.IsContextPropagated = true);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("orders", UriKind.Relative));
        request.WithContext(new FixedContext());

        Assert.False(request.Headers.Contains(ContextHeaders.TraceParent));
        await outbound.Client.Http.SendAsync(request, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Setting_the_context_headers_of_a_client_by_configuration_is_enough()
    {
        await using var outbound = await Outbound.StartAsync(
            configuration: new() { ["Moderato:Http:Clients:payments:IsContextPropagated"] = "true" });
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("orders", UriKind.Relative));
        request.WithContext(new FixedContext());

        await outbound.Client.Http.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(TestTenants.Acme, outbound.Network.Headers.Single()[ContextHeaders.TenantId]);
    }

    [Fact]
    public void The_trace_propagator_writes_traceparent_but_no_baggage()
    {
        using var source = new ActivitySource("test.propagation");
        using var listener = new ActivityListener
        {
            ShouldListenTo = candidate => candidate.Name == "test.propagation",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        using var activity = source.StartActivity("call");
        Assert.NotNull(activity);
        activity.AddBaggage("tenant", TestTenants.Acme);
        var carrier = new Dictionary<string, string>();

        new TraceOnlyPropagator().Inject(
            activity,
            carrier,
            (target, name, value) => ((Dictionary<string, string>)target!)[name] = value);

        Assert.Contains("traceparent", carrier.Keys);
        Assert.DoesNotContain("baggage", carrier.Keys);
    }

    [Fact]
    public void The_default_propagator_does_write_baggage_which_is_why_it_is_replaced()
    {
        using var source = new ActivitySource("test.propagation.default");
        using var listener = new ActivityListener
        {
            ShouldListenTo = candidate => candidate.Name == "test.propagation.default",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        using var activity = source.StartActivity("call");
        Assert.NotNull(activity);
        activity.AddBaggage("tenant", TestTenants.Acme);
        var carrier = new Dictionary<string, string>();

        DistributedContextPropagator.CreateDefaultPropagator().Inject(
            activity,
            carrier,
            (target, name, value) => ((Dictionary<string, string>)target!)[name] = value);

        Assert.Contains("baggage", carrier.Keys);
    }

    [Fact]
    public void An_idempotency_key_must_be_visible_ASCII()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("orders", UriKind.Relative));

        Assert.Throws<ArgumentException>(() => request.WithIdempotencyKey("has space"));
        Assert.Throws<ArgumentException>(() => request.WithIdempotencyKey(new string('x', 256)));
    }

    [Fact]
    public void An_idempotency_key_goes_out_as_a_quoted_string_with_its_quotes_escaped()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("orders", UriKind.Relative));

        request.WithIdempotencyKey("a\"b\\c");

        Assert.Equal("\"a\\\"b\\\\c\"", request.Headers.GetValues("Idempotency-Key").Single());
    }

    [Fact]
    public void Without_a_given_key_a_new_one_is_generated_each_time()
    {
        using var first = new HttpRequestMessage(HttpMethod.Post, new Uri("orders", UriKind.Relative));
        first.WithIdempotencyKey();
        using var second = new HttpRequestMessage(HttpMethod.Post, new Uri("orders", UriKind.Relative));
        second.WithIdempotencyKey();

        Assert.NotEqual(
            first.Headers.GetValues("Idempotency-Key").Single(),
            second.Headers.GetValues("Idempotency-Key").Single());
    }

    [Fact]
    public void A_request_is_repeatable_by_method_or_by_key()
    {
        using var get = new HttpRequestMessage(HttpMethod.Get, new Uri("x", UriKind.Relative));
        using var post = new HttpRequestMessage(HttpMethod.Post, new Uri("x", UriKind.Relative));
        using var keyed = new HttpRequestMessage(HttpMethod.Post, new Uri("x", UriKind.Relative));
        keyed.WithIdempotencyKey();

        Assert.True(get.IsRepeatable());
        Assert.False(post.IsRepeatable());
        Assert.True(keyed.IsRepeatable());
    }
}
