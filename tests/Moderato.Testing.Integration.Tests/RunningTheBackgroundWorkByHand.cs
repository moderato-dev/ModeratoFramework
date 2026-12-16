using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Jobs;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.InProcess;

namespace Moderato.Testing.Integration.Tests;

/// <summary>
/// The app under test runs with the relay and the job worker off; a test runs them itself, on the fake clock:
/// <c>RelayAsync</c> for one relay pass, <c>Jobs</c> for the in-memory job adapter.
/// </summary>
public sealed class RunningTheBackgroundWorkByHand
{
    private const string OrderPaidType = "orders.order-paid.v1";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task One_relay_pass_sends_what_the_modules_committed_to_their_outboxes()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.ConfigureServices(services =>
        {
            services.AddMessaging("orders", m => m.Publishes<OrderPaid>().UseInMemoryStores());
            services.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(relay => relay.IsEnabled = false));
        });
        app.StartServer();
        var outbox = (InMemoryOutboxStore)app.Services.GetRequiredKeyedService<IOutboxStore>("orders");
        outbox.Append(new MessageEnvelope
        {
            MessageId = Guid.CreateVersion7(),
            Type = OrderPaidType,
            Source = "orders",
            OccurredAt = app.Time.GetUtcNow(),
            Body = Encoding.UTF8.GetBytes("{}"),
        });

        var relayed = await app.RelayAsync(Cancellation);

        Assert.Equal(1, relayed);
        Assert.Equal(OutboxEntryState.Sent, Assert.Single(outbox.Entries).State);
    }

    [Fact]
    public async Task Relaying_in_an_app_without_messaging_says_what_is_missing()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.StartServer();

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => app.RelayAsync(Cancellation));

        Assert.Contains("AddModeratoMessaging", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_in_memory_job_adapter_is_at_hand()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.ConfigureServices(services => services.AddModeratoJobs(jobs => jobs.UseInMemory()));
        app.StartServer();

        Assert.Same(app.Services.GetRequiredService<InMemoryJobs>(), app.Jobs);
    }

    [Fact]
    public async Task Jobs_of_an_app_on_another_job_adapter_say_what_is_missing()
    {
        await using var app = new ModeratoWebApplicationFactory<Program>();
        app.StartServer();

        var refusal = Assert.Throws<InvalidOperationException>(() => app.Jobs);

        Assert.Contains("UseInMemory", refusal.Message, StringComparison.Ordinal);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812", Justification = "Declared for the registry; the test appends its envelope directly.")]
    private sealed record OrderPaid(int OrderId) : IIntegrationEvent<OrderPaid>
    {
        public static string MessageType => OrderPaidType;
    }
}
