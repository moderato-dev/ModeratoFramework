using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Context;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.Tests.Fixtures;
using Moderato.Results;

namespace Moderato.Messaging.Tests;

public sealed class PumpingAMessage : IDisposable
{
    private const string Subscription = "orders.payments.payment-succeeded.v1";
    private const string TraceParent = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01";

    private readonly FakeTimeProvider _time = new(MessagingTestHost.Start);
    private readonly HandlerScript _script = new();
    private readonly ServiceProvider _provider;
    private readonly IMessagePump _pump;

    public PumpingAMessage()
    {
        _provider = MessagingTestHost.Services(_time, _script).AddSample()
            .AddModeratoMessaging(
                m => m.UseTransport(_ => new RecordingTransport()).ConfigurePump(o => o.MaxHandlerAttempts = 3))
            .Build();
        _pump = _provider.GetRequiredService<IMessagePump>();
    }

    public void Dispose() => _provider.Dispose();

    private sealed record OrderNotFoundError(long OrderId) : DomainError("orders.not-found");

    private static MessageEnvelope PaymentSucceeded(
        string body = """{"orderId":7}""",
        Dictionary<string, string>? headers = null) => new()
        {
            MessageId = Guid.CreateVersion7(MessagingTestHost.Start),
            Type = MessagingTestHost.PaymentSucceededType,
            Source = "payments",
            OccurredAt = MessagingTestHost.Start,
            Body = Encoding.UTF8.GetBytes(body),
            Headers = headers ?? [],
        };

    private Task<DeliveryResult> DeliverAsync(
        MessageEnvelope envelope,
        string subscription = Subscription,
        int deliveryCount = 1) =>
        _pump.DeliverAsync(subscription, envelope, deliveryCount, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Deserialises_the_body_and_calls_the_subscribed_handler()
    {
        var envelope = PaymentSucceeded();

        var result = await DeliverAsync(envelope, deliveryCount: 2);

        Assert.Equal(DeliveryStatus.Handled, result.Status);
        var call = Assert.Single(_script.Calls);
        Assert.Equal(new PaymentSucceededIntegrationEvent(new OrderId(7)), call.Message);
        Assert.Equal(
            new MessageContext(
                envelope.MessageId,
                MessagingTestHost.PaymentSucceededType,
                "payments",
                MessagingTestHost.Start,
                2),
            call.Context);
    }

    [Fact]
    public async Task Records_the_message_in_the_inbox_so_a_redelivery_is_a_duplicate()
    {
        var envelope = PaymentSucceeded();

        var first = await DeliverAsync(envelope);
        var second = await DeliverAsync(envelope, deliveryCount: 2);

        Assert.Equal(DeliveryStatus.Handled, first.Status);
        Assert.Equal(DeliveryStatus.Duplicate, second.Status);
        Assert.Single(_script.Calls);
    }

    [Fact]
    public async Task Runs_every_delivery_in_a_new_scope_with_the_publishers_context()
    {
        Assert.Equal(
            DeliveryStatus.Handled,
            (await DeliverAsync(PaymentSucceeded(headers: new() { [ContextHeaders.UserId] = "user-42" }))).Status);
        Assert.Equal(DeliveryStatus.Handled, (await DeliverAsync(PaymentSucceeded())).Status);

        Assert.Equal(["user-42", null], _script.Calls.Select(call => call.TriggeredByUserId));
        Assert.All(_script.Calls, call =>
        {
            Assert.Null(call.UserId);
            Assert.StartsWith("system:handler:", call.SystemActor, StringComparison.Ordinal);
        });
        Assert.NotSame(_script.Calls[0].Scope, _script.Calls[1].Scope);
    }

    [Fact]
    public async Task Continues_the_publishers_trace_in_a_consume_activity()
    {
        using var recorder = new ActivityRecorder();

        var result = await DeliverAsync(
            PaymentSucceeded(headers: new() { [ContextHeaders.TraceParent] = TraceParent }));

        Assert.Equal(DeliveryStatus.Handled, result.Status);

        var consume = Assert.Single(
            recorder.InTrace(
                ActivityTraceId.CreateFromString("0af7651916cd43dd8448eb211c80319c"),
                MessagingTelemetry.ConsumeActivityName));
        Assert.Equal(ActivityKind.Consumer, consume.Kind);
        Assert.Equal("b7ad6b7169203331", consume.ParentSpanId.ToHexString());
        Assert.Same(consume, _script.Calls[0].Activity);
        Assert.Equal(Subscription, consume.GetTagItem("messaging.consumer.group.name"));
    }

    [Fact]
    public async Task Leaves_the_inbox_untouched_when_the_handler_throws_so_the_redelivery_runs_again()
    {
        _script.ThenThrow(nameof(MarkOrderPaid));
        var envelope = PaymentSucceeded();

        await Assert.ThrowsAsync<InvalidOperationException>(() => DeliverAsync(envelope));
        var redelivered = await DeliverAsync(envelope, deliveryCount: 2);

        Assert.Equal(DeliveryStatus.Handled, redelivered.Status);
        Assert.Equal(2, _script.Calls.Count);
    }

    [Fact]
    public async Task Retries_a_retry_outcome_in_a_fresh_scope()
    {
        _script.Then(nameof(MarkOrderPaid), () => MessageOutcome.Retry(new ConcurrencyConflictError()));

        var result = await DeliverAsync(PaymentSucceeded());

        Assert.Equal(DeliveryStatus.Handled, result.Status);
        Assert.Equal(2, _script.Calls.Count);
        Assert.NotSame(_script.Calls[0].Scope, _script.Calls[1].Scope);
    }

    [Fact]
    public async Task Fails_the_delivery_when_the_handler_keeps_asking_for_a_retry()
    {
        for (var i = 0; i < 3; i++)
        {
            _script.Then(nameof(MarkOrderPaid), () => MessageOutcome.Retry(new ConcurrencyConflictError()));
        }

        var error = await Assert.ThrowsAnyAsync<Exception>(() => DeliverAsync(PaymentSucceeded()));

        Assert.Contains("concurrency.conflict", error.Message, StringComparison.Ordinal);
        Assert.Equal(3, _script.Calls.Count);
    }

    [Fact]
    public async Task Rejects_a_message_the_handler_rejects_with_the_error_as_reason()
    {
        _script.Then(nameof(MarkOrderPaid), () => MessageOutcome.Reject(new OrderNotFoundError(7)));
        var envelope = PaymentSucceeded();

        var result = await DeliverAsync(envelope);

        Assert.Equal(DeliveryStatus.Rejected, result.Status);
        Assert.StartsWith("orders.not-found", result.Reason, StringComparison.Ordinal);
        Assert.Single(_script.Calls);
    }

    [Fact]
    public async Task Does_not_record_a_rejected_message_in_the_inbox()
    {
        _script.Then(nameof(MarkOrderPaid), () => MessageOutcome.Reject(new OrderNotFoundError(7)));
        var envelope = PaymentSucceeded();

        Assert.Equal(DeliveryStatus.Rejected, (await DeliverAsync(envelope)).Status);
        var replayed = await DeliverAsync(envelope);

        Assert.Equal(DeliveryStatus.Handled, replayed.Status);
    }

    [Fact]
    public async Task Fails_the_delivery_when_the_handler_returns_no_outcome()
    {
        _script.Then(nameof(MarkOrderPaid), () => default);

        await Assert.ThrowsAsync<InvalidOperationException>(() => DeliverAsync(PaymentSucceeded()));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"orderId":"seven"}""")]
    public async Task Rejects_a_body_that_is_not_the_event_without_calling_the_handler(string body)
    {
        var result = await DeliverAsync(PaymentSucceeded(body));

        Assert.Equal(DeliveryStatus.Rejected, result.Status);
        Assert.Contains(MessagingTestHost.PaymentSucceededType, result.Reason, StringComparison.Ordinal);
        Assert.Empty(_script.Calls);
    }

    [Fact]
    public async Task Has_no_handler_for_an_unknown_subscription() =>
        Assert.Equal(
            DeliveryStatus.NoHandler,
            (await DeliverAsync(PaymentSucceeded(), "billing.payments.payment-succeeded.v1")).Status);

    [Fact]
    public async Task Has_no_handler_for_a_message_type_the_subscription_does_not_take() =>
        Assert.Equal(
            DeliveryStatus.NoHandler,
            (await DeliverAsync(PaymentSucceeded() with { Type = "payments.payment-failed.v1" })).Status);
}
