using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.Testing.Integration.Tests.Fixtures;

namespace Moderato.Testing.Integration.Tests;

public sealed class DeliveringAnEventToAModuleHost
{
    private const string Acme = TestTenants.Acme;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static ModuleHostBuilder Acmes() => ModuleHostBuilder.For<TestModule>().WithTenants(Acme);

    [Fact]
    public async Task Delivering_an_integration_event_runs_the_module_subscription_in_its_tenant()
    {
        await using var host = await Acmes().StartAsync(Cancellation);

        var results = await host.DeliverAsync(new PartnerNotified("ref-1"), Acme, Cancellation);

        Assert.Equal(DeliveryStatus.Handled, Assert.Single(results).Status);
        var received = Assert.Single(host.Services.GetRequiredService<ReceivedNotifications>().All);
        Assert.Equal(("ref-1", Acme), received);
    }

    [Fact]
    public async Task A_delivered_event_is_handled_once_by_the_inbox()
    {
        await using var host = await Acmes().StartAsync(Cancellation);
        var messageId = Guid.CreateVersion7();

        await host.DeliverAsync(new PartnerNotified("ref-1"), Acme, messageId, Cancellation);
        var second = await host.DeliverAsync(new PartnerNotified("ref-1"), Acme, messageId, Cancellation);

        Assert.Equal(DeliveryStatus.Duplicate, Assert.Single(second).Status);
        Assert.Single(host.Services.GetRequiredService<ReceivedNotifications>().All);
    }

    [Fact]
    public async Task Delivering_an_event_with_null_in_a_non_nullable_member_fails_as_publish_does()
    {
        await using var host = await Acmes().StartAsync(Cancellation);

        await Assert.ThrowsAsync<System.Text.Json.JsonException>(
            () => host.DeliverAsync(new PartnerNotified(null!), Acme, Cancellation));
    }

    [Fact]
    public async Task Delivering_an_event_no_subscription_wants_says_so()
    {
        await using var host = await Acmes().StartAsync(Cancellation);

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(
            () => host.DeliverAsync(new TestModuleThingHappened("x"), Acme, Cancellation));

        Assert.Contains(TestModuleThingHappened.MessageType, refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Relay_and_jobs_run_by_hand_in_a_module_host()
    {
        await using var host = await Acmes().StartAsync(Cancellation);
        var outbox = (InMemoryOutboxStore)host.Services.GetRequiredKeyedService<IOutboxStore>("testModule");
        outbox.Append(new MessageEnvelope
        {
            MessageId = Guid.CreateVersion7(),
            Type = TestModuleThingHappened.MessageType,
            Source = "testModule",
            OccurredAt = host.Time.GetUtcNow(),
            Body = Encoding.UTF8.GetBytes("{}"),
        });
        var before = host.Time.GetUtcNow();

        var relayed = await host.RelayAsync(Cancellation);
        await host.Jobs.AdvanceAsync(TimeSpan.FromHours(1), host.Time.Advance, Cancellation);

        Assert.Equal(1, relayed);
        Assert.Equal(before.AddHours(1), host.Time.GetUtcNow());
    }
}
