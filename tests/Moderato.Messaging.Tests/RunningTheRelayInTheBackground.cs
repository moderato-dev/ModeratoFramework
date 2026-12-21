using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Moderato.Messaging.InProcess;
using Moderato.Messaging.Tests.Fixtures;

namespace Moderato.Messaging.Tests;

public sealed class RunningTheRelayInTheBackground : IAsyncDisposable
{
    private static readonly TimeSpan Bounded = TimeSpan.FromSeconds(10);

    private readonly ObservedTimeProvider _time = new(new FakeTimeProvider(MessagingTestHost.Start));
    private readonly RecordingTransport _transport = new();
    private IHost? _host;

    public async ValueTask DisposeAsync()
    {
        _transport.Gate?.TrySetResult();
        if (_host is not null)
        {
            await _host.StopAsync(CancellationToken.None);
            _host.Dispose();
        }
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private HostApplicationBuilder Builder(
        Action<ModuleMessagingBuilder>? stores = null,
        Dictionary<string, string?>? settings = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(
            settings ?? new() { ["Moderato:Messaging:Relay:PollingInterval"] = "00:01:00" });
        builder.Services.AddSingleton<TimeProvider>(_time);
        builder.Services.AddMessaging("orders", m =>
        {
            m.Publishes<OrderPaidIntegrationEvent>();
            (stores ?? (module => module.UseInMemoryStores())).Invoke(m);
        });
        builder.AddModeratoMessaging(m => m.UseTransport(_ => _transport));
        return builder;
    }

    private async Task<IHost> StartAsync(HostApplicationBuilder builder)
    {
        _host = builder.Build();
        var waiting = _time.NextTimer();
        await _host.StartAsync(Token);
        await waiting.WaitAsync(Bounded, Token);
        return _host;
    }

    private static MessageEnvelope Envelope(TimeProvider time) => new()
    {
        MessageId = Guid.CreateVersion7(time.GetUtcNow()),
        Type = MessagingTestHost.OrderPaidType,
        Source = "orders",
        OccurredAt = time.GetUtcNow(),
        Body = Encoding.UTF8.GetBytes("{}"),
    };

    [Fact]
    public async Task Relays_a_committed_message_at_once_without_waiting_for_the_next_poll()
    {
        var host = await StartAsync(Builder());

        host.Services.OutboxStore().Append(Envelope(_time));

        await _transport.SendStarted.Task.WaitAsync(Bounded, Token);
    }

    [Fact]
    public async Task Polls_at_the_configured_interval_for_messages_committed_without_a_nudge()
    {
        var silentStore = new InMemoryOutboxStore(_time);
        await StartAsync(Builder(m => m.Services.AddKeyedSingleton<IOutboxStore>("orders", silentStore)));
        silentStore.Append(Envelope(_time));

        _time.Fake.Advance(TimeSpan.FromSeconds(59));
        Assert.False(_transport.SendStarted.Task.IsCompleted);
        _time.Fake.Advance(TimeSpan.FromSeconds(1));

        await _transport.SendStarted.Task.WaitAsync(Bounded, Token);
    }

    [Fact]
    public async Task Finishes_the_batch_in_flight_when_the_host_stops()
    {
        _transport.Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var host = await StartAsync(Builder());
        var store = host.Services.OutboxStore();
        store.Append(Envelope(_time));
        await _transport.SendStarted.Task.WaitAsync(Bounded, Token);

        var stopping = host.StopAsync(Token);
        _transport.Gate.SetResult();
        await stopping.WaitAsync(Bounded, Token);

        Assert.Equal(OutboxEntryState.Sent, Assert.Single(store.Entries).State);
    }

    [Fact]
    public async Task Abandons_the_batch_in_flight_when_the_shutdown_times_out_and_leaves_it_leased()
    {
        _transport.Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var host = await StartAsync(Builder());
        var store = host.Services.OutboxStore();
        store.Append(Envelope(_time));
        await _transport.SendStarted.Task.WaitAsync(Bounded, Token);

        await host.StopAsync(new CancellationToken(canceled: true)).WaitAsync(Bounded, Token);

        var entry = Assert.Single(store.Entries);
        Assert.Equal(OutboxEntryState.Pending, entry.State);
        Assert.Equal(0, entry.FailedAttempts);
    }

    [Fact]
    public async Task Stopping_twice_at_once_and_again_after_the_host_was_disposed_is_clean()
    {
        var host = await StartAsync(Builder());
        var hosted = host.Services.GetServices<IHostedService>().ToList();

        await Task.WhenAll(
            hosted.Select(service => service.StopAsync(Token)).Concat(
                hosted.Select(service => service.StopAsync(Token))));
        host.Dispose();
        _host = null;

        foreach (var service in hosted)
            await service.StopAsync(new CancellationToken(canceled: true)).WaitAsync(Bounded, Token);
    }

    [Fact]
    public async Task Does_not_relay_when_disabled()
    {
        var builder = Builder(settings: new() { ["Moderato:Messaging:Relay:IsEnabled"] = "false" });
        _host = builder.Build();
        await _host.StartAsync(Token);

        _host.Services.OutboxStore().Append(Envelope(_time));
        var relayedByHand = await _host.Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(Token);

        Assert.Equal(1, relayedByHand);
    }

    [Fact]
    public void Binds_the_options_from_configuration()
    {
        _host = Builder(settings: new()
        {
            ["Moderato:Messaging:Relay:BatchSize"] = "7",
            ["Moderato:Messaging:Relay:PollingInterval"] = "00:00:02",
            ["Moderato:Messaging:Relay:LeaseDuration"] = "00:02:00",
            ["Moderato:Messaging:Relay:RetryBaseDelay"] = "00:00:03",
            ["Moderato:Messaging:Relay:RetryBackoffFactor"] = "1.5",
            ["Moderato:Messaging:Relay:RetryMaxDelay"] = "00:30:00",
            ["Moderato:Messaging:Relay:RetryJitterRatio"] = "0.1",
            ["Moderato:Messaging:Relay:MaxAttempts"] = "5",
            ["Moderato:Messaging:Pump:MaxHandlerAttempts"] = "4",
        }).Build();

        var relay = _host.Services.GetRequiredService<IOptions<OutboxRelayOptions>>().Value;
        Assert.Equal(
            (
                7,
                TimeSpan.FromSeconds(2),
                TimeSpan.FromMinutes(2),
                TimeSpan.FromSeconds(3),
                1.5,
                TimeSpan.FromMinutes(30),
                0.1,
                5,
                true),
            (
                relay.BatchSize,
                relay.PollingInterval,
                relay.LeaseDuration,
                relay.RetryBaseDelay,
                relay.RetryBackoffFactor,
                relay.RetryMaxDelay,
                relay.RetryJitterRatio,
                relay.MaxAttempts,
                relay.IsEnabled));
        Assert.Equal(4, _host.Services.GetRequiredService<IOptions<MessagePumpOptions>>().Value.MaxHandlerAttempts);
    }

    [Theory]
    [InlineData("BatchSize", "0")]
    [InlineData("MaxAttempts", "0")]
    [InlineData("RetryJitterRatio", "1.5")]
    [InlineData("RetryBackoffFactor", "0.5")]
    [InlineData("PollingInterval", "00:00:00")]
    public async Task Fails_to_start_with_invalid_options(string setting, string value)
    {
        _host = Builder(settings: new() { [$"Moderato:Messaging:Relay:{setting}"] = value }).Build();

        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => _host.StartAsync(Token));

        Assert.Contains(setting, error.Message, StringComparison.Ordinal);
        _host.Dispose();
        _host = null;
    }

    [Fact]
    public async Task Fails_to_start_when_the_retry_delay_exceeds_its_maximum()
    {
        _host = Builder(settings: new()
        {
            ["Moderato:Messaging:Relay:RetryBaseDelay"] = "00:10:00",
            ["Moderato:Messaging:Relay:RetryMaxDelay"] = "00:01:00",
        }).Build();

        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => _host.StartAsync(Token));

        Assert.Contains("RetryMaxDelay", error.Message, StringComparison.Ordinal);
        _host.Dispose();
        _host = null;
    }
}
