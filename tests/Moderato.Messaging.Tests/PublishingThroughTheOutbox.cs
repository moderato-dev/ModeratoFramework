using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Context;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.InProcess;
using Moderato.Messaging.Tests.Fixtures;

namespace Moderato.Messaging.Tests;

public sealed class PublishingThroughTheOutbox : IDisposable
{
    private readonly FakeTimeProvider _time = new(MessagingTestHost.Start);
    private readonly HandlerScript _script = new();
    private readonly ServiceProvider _provider;

    public PublishingThroughTheOutbox() => _provider = MessagingTestHost.Services(_time, _script).AddSample().Build();

    public void Dispose() => _provider.Dispose();

    private MessageEnvelope Appended() => Assert.Single(_provider.OutboxStore().Entries).Envelope;

    [Fact]
    public void Appends_an_envelope_with_wire_name_source_and_time()
    {
        _provider.Publish(new OrderPaidIntegrationEvent(new OrderId(7), 12.5m));

        var envelope = Appended();
        Assert.Equal(MessagingTestHost.OrderPaidType, envelope.Type);
        Assert.Equal("orders", envelope.Source);
        Assert.Equal(MessagingTestHost.Start, envelope.OccurredAt);
        Assert.Null(envelope.PartitionKey);
    }

    [Fact]
    public void Gives_every_message_a_time_ordered_v7_id()
    {
        _provider.Publish(new OrderPaidIntegrationEvent(new OrderId(1), 1m));
        _time.Advance(TimeSpan.FromSeconds(1));
        _provider.Publish(new OrderPaidIntegrationEvent(new OrderId(2), 1m));

        var ids = _provider.OutboxStore().Entries.Select(entry => entry.Envelope.MessageId).ToList();
        Assert.All(ids, id => Assert.Equal(7, id.Version));
        Assert.True(ids[0].CompareTo(ids[1]) < 0);
    }

    [Fact]
    public void Serialises_the_body_as_camel_case_json_with_ids_as_raw_values()
    {
        _provider.Publish(new OrderPaidIntegrationEvent(new OrderId(7), 12.5m));

        Assert.Equal("""{"orderId":7,"amount":12.5}""", Encoding.UTF8.GetString(Appended().Body.Span));
    }

    [Fact]
    public void Keeps_the_partition_key()
    {
        _provider.Publish(new OrderPaidIntegrationEvent(new OrderId(7), 1m), partitionKey: "7");

        Assert.Equal("7", Appended().PartitionKey);
    }

    [Fact]
    public void Captures_the_context_of_the_publishing_scope_in_the_headers()
    {
        _provider.Publish(new OrderPaidIntegrationEvent(new OrderId(7), 1m), userId: "user-42");

        Assert.Equal("user-42", Appended().Headers[ContextHeaders.UserId]);
    }

    [Fact]
    public void Captures_a_publish_activity_as_the_parent_of_the_consumer()
    {
        using var recorder = new ActivityRecorder();
        using var request = new Activity("request");
        request.SetIdFormat(ActivityIdFormat.W3C).Start();

        _provider.Publish(new OrderPaidIntegrationEvent(new OrderId(7), 1m));

        var publish = Assert.Single(recorder.InTrace(request.TraceId, MessagingTelemetry.PublishActivityName));
        Assert.Equal(ActivityKind.Producer, publish.Kind);
        Assert.Equal(request.SpanId, publish.ParentSpanId);
        Assert.Equal(publish.Id, Appended().Headers[ContextHeaders.TraceParent]);
        Assert.Equal(MessagingTestHost.OrderPaidType, publish.GetTagItem("messaging.destination.name"));
    }

    [Fact]
    public void Rejects_an_event_type_the_module_does_not_publish()
    {
        using var scope = _provider.CreateScope();
        var outbox = scope.ServiceProvider.GetRequiredKeyedService<IOutbox>("orders");

        var error = Assert.Throws<InvalidOperationException>(() => outbox.Publish(new UnregisteredIntegrationEvent(1)));

        Assert.Contains(nameof(UnregisteredIntegrationEvent), error.Message, StringComparison.Ordinal);
        Assert.Empty(_provider.OutboxStore().Entries);
    }

    [Fact]
    public void Rejects_an_event_type_another_module_publishes()
    {
        using var provider = MessagingTestHost.Services(_time, _script).AddSample()
            .AddMessaging("archive", m => m.UseInMemoryStores()).Build();
        using var scope = provider.CreateScope();
        var outbox = scope.ServiceProvider.GetRequiredKeyedService<IOutbox>("archive");

        Assert.Throws<InvalidOperationException>(
            () => outbox.Publish(new OrderPaidIntegrationEvent(new OrderId(7), 1m)));
    }
}

