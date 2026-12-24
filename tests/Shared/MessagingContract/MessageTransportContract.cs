using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Messaging.Abstractions;
using Moderato.Results;

namespace Moderato.Messaging.Contract;

/// <summary>A started host with the transport under test; disposing it stops it.</summary>
public interface IMessagingContractHost : IAsyncDisposable
{
    /// <summary>The host's services: <see cref="IMessageTransport"/>, the <see cref="ContractProbe"/>.</summary>
    IServiceProvider Services { get; }
}

/// <summary>
/// What every <see cref="IMessageTransport"/> adapter must do, written against the ports only. Derive, start a host
/// with the adapter in <see cref="StartHostAsync"/> (the outbox relay off: the contract sends itself and plays the
/// relay's retry role), and give the modules stores in <see cref="UseStores"/>. Brokers: raise
/// <see cref="DeliveryTimeout"/> and override <see cref="AssertDeadLetteredAsync"/>.
/// </summary>
public abstract class MessageTransportContract
{
    /// <summary>The first consuming module.</summary>
    public const string Alpha = "alpha";

    /// <summary>The second consuming module.</summary>
    public const string Beta = "beta";

    /// <summary>The wire name of <see cref="ContractHappened"/>.</summary>
    public const string HappenedType = "contract.happened.v1";

    /// <summary>The wire name of <see cref="ContractOtherHappened"/>.</summary>
    public const string OtherHappenedType = "contract.other-happened.v1";

    private const string TraceParent = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01";

    /// <summary>
    /// The upper bound of every wait for a delivery. In-process deliveries complete before the send returns.
    /// </summary>
    protected virtual TimeSpan DeliveryTimeout => TimeSpan.FromSeconds(30);

    /// <summary>
    /// How often the contract resends messages the transport reported as transiently failed (the relay's role).
    /// </summary>
    protected virtual int MaxSendAttempts => 5;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>
    /// Builds and starts a host: <paramref name="configureModules"/> registers the modules, the adapter adds its
    /// transport.
    /// </summary>
    /// <param name="configureModules">Registers the probe and the modules' messaging; call it on the host's
    /// services.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>The started host.</returns>
    protected abstract Task<IMessagingContractHost> StartHostAsync(
        Action<IServiceCollection> configureModules,
        CancellationToken cancellationToken);

    /// <summary>Gives a contract module its outbox and inbox stores.</summary>
    /// <param name="messaging">The module's messaging builder.</param>
    protected abstract void UseStores(ModuleMessagingBuilder messaging);

    /// <summary>
    /// Asserts that the message was dead-lettered with <paramref name="reason"/>. Default: the send reported it as a
    /// permanent failure (in-process). A broker adapter whose send succeeded checks its dead-letter queue instead.
    /// </summary>
    /// <param name="host">The host.</param>
    /// <param name="envelope">The message.</param>
    /// <param name="permanentFailures">What the sends reported as permanent.</param>
    /// <param name="reason">A part of the expected reason.</param>
    /// <returns>A task that completes when asserted.</returns>
    protected virtual Task AssertDeadLetteredAsync(
        IMessagingContractHost host,
        MessageEnvelope envelope,
        IReadOnlyList<SendFailure> permanentFailures,
        string reason)
    {
        var failure = Assert.Single(permanentFailures, failure => failure.MessageId == envelope.MessageId);
        Assert.Contains(reason, failure.Error, StringComparison.Ordinal);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Delivers_a_message_to_its_subscriber_with_body_and_metadata()
    {
        await using var host = await StartAsync();
        var envelope = Happened("hello", 1);

        await SendAsync(host, envelope);
        await WaitAsync(host, calls => calls.Count == 1);

        var call = Assert.Single(Probe(host).Calls);
        Assert.Equal(Alpha, call.Module);
        Assert.Equal(new ContractHappened("hello", 1), call.Message);
        Assert.Equal(
            (envelope.MessageId, HappenedType, "contract", envelope.OccurredAt),
            (call.Context.MessageId, call.Context.Type, call.Context.Source, call.Context.OccurredAt));
        Assert.True(call.Context.DeliveryCount >= 1);
    }

    [Fact]
    public async Task Delivers_a_message_to_every_subscribing_module()
    {
        await using var host = await StartAsync(isBetaSubscribedToHappened: true);

        await SendAsync(host, Happened("hello", 1));
        await WaitAsync(host, calls => calls.Count == 2);

        Assert.Equal([Alpha, Beta], Probe(host).Calls.Select(call => call.Module).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Delivers_a_message_only_to_subscribers_of_its_type()
    {
        await using var host = await StartAsync();

        await SendAsync(host, Happened("hello", 1), OtherHappened("other"));
        await WaitAsync(host, calls => calls.Count == 2);

        Assert.IsType<ContractHappened>(Assert.Single(Probe(host).CallsOf(Alpha)).Message);
        Assert.IsType<ContractOtherHappened>(Assert.Single(Probe(host).CallsOf(Beta)).Message);
    }

    [Fact]
    public async Task Handles_a_redelivered_message_once_per_subscriber()
    {
        await using var host = await StartAsync();
        var envelope = Happened("once", 1) with { PartitionKey = "p1" };
        var sentinel = Happened("sentinel", 2) with { PartitionKey = "p1" };

        await SendAsync(host, envelope);
        await SendAsync(host, envelope);
        await SendAsync(host, sentinel);
        await WaitAsync(host, calls => calls.Any(call => call.Context.MessageId == sentinel.MessageId));

        Assert.Single(Probe(host).Calls, call => call.Context.MessageId == envelope.MessageId);
    }

    [Fact]
    public async Task Delivers_messages_with_the_same_partition_key_in_order()
    {
        await using var host = await StartAsync();
        var batch = Enumerable.Range(1, 5).Select(
            sequence => Happened("ordered", sequence) with { PartitionKey = "account-1" }).ToArray();

        await SendAsync(host, batch);
        await WaitAsync(host, calls => calls.Count == 5);

        Assert.Equal([1, 2, 3, 4, 5], Probe(host).Calls.Select(call => ((ContractHappened)call.Message).Sequence));
    }

    [Fact]
    public async Task Redelivers_a_message_whose_subscriber_failed_until_it_is_handled_once_by_each()
    {
        await using var host = await StartAsync(isBetaSubscribedToHappened: true);
        Probe(host).Then(Alpha, () => throw new InvalidOperationException("Database unreachable."));
        var envelope = Happened("retry", 1);

        await SendAsync(host, envelope);
        await WaitAsync(
            host,
            calls => calls.Count(call => call.Module == Alpha) == 2 && calls.Any(call => call.Module == Beta));

        Assert.Equal(2, Probe(host).CallsOf(Alpha).Count);
        Assert.Single(Probe(host).CallsOf(Beta));
        Assert.True(Probe(host).CallsOf(Alpha)[1].Context.DeliveryCount > 1);
    }

    [Fact]
    public async Task Dead_letters_a_rejected_message_without_delivering_it_again()
    {
        await using var host = await StartAsync();
        Probe(host).Then(Alpha, () => MessageOutcome.Reject(new ContractRejectedError()));
        var envelope = Happened("poison", 1);

        var permanentFailures = await SendAsync(host, envelope);
        await WaitAsync(host, calls => calls.Count == 1);

        await AssertDeadLetteredAsync(host, envelope, permanentFailures, "contract.rejected");
        Assert.Single(Probe(host).Calls);
    }

    [Fact]
    public async Task Dead_letters_a_body_that_is_not_the_event_without_calling_the_handler()
    {
        await using var host = await StartAsync();
        var poison = Happened("poison", 1) with { Body = "not json"u8.ToArray() };
        var sentinel = Happened("sentinel", 2);

        var permanentFailures = await SendAsync(host, poison, sentinel);
        await WaitAsync(host, calls => calls.Count == 1);

        await AssertDeadLetteredAsync(host, poison, permanentFailures, HappenedType);
        Assert.Equal(sentinel.MessageId, Assert.Single(Probe(host).Calls).Context.MessageId);
    }

    [Fact]
    public async Task Runs_the_handler_as_a_system_actor_that_keeps_the_publishers_user()
    {
        await using var host = await StartAsync();
        var envelope = Happened("user", 1) with
        {
            Headers = new Dictionary<string, string> { [ContextHeaders.UserId] = "user-42" }
        };

        await SendAsync(host, envelope);
        await WaitAsync(host, calls => calls.Count == 1);

        var call = Assert.Single(Probe(host).Calls);
        Assert.Equal((null, "user-42"), (call.UserId, call.TriggeredByUserId));
        Assert.StartsWith("system:handler:", call.SystemActor, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Continues_the_publishers_trace_in_the_handler()
    {
        using var listener = new ActivityListener
        {
            ShouldListenTo = source =>
                source.Name is MessagingTelemetry.ActivitySourceName or ContextTelemetry.ActivitySourceName,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        await using var host = await StartAsync();
        var envelope = Happened("trace", 1) with
        {
            Headers = new Dictionary<string, string> { [ContextHeaders.TraceParent] = TraceParent }
        };

        await SendAsync(host, envelope);
        await WaitAsync(host, calls => calls.Count == 1);

        Assert.Equal(
            ActivityTraceId.CreateFromString("4bf92f3577b34da6a3ce929d0e0e4736"),
            Assert.Single(Probe(host).Calls).TraceId);
    }

    [Fact]
    public async Task Accepts_a_message_nobody_subscribes_to()
    {
        await using var host = await StartAsync();
        var unsubscribed = Happened("nobody", 1) with { Type = "contract.nobody-listens.v1" };

        var failures = await host.Services.GetRequiredService<IMessageTransport>().SendAsync([unsubscribed], Token);

        Assert.Empty(failures);
    }

    /// <summary>
    /// Sends like the relay: resends what failed transiently, a bounded number of times; returns the permanent
    /// failures.
    /// </summary>
    protected async Task<IReadOnlyList<SendFailure>> SendAsync(
        IMessagingContractHost host,
        params MessageEnvelope[] batch)
    {
        ArgumentNullException.ThrowIfNull(host);
        var transport = host.Services.GetRequiredService<IMessageTransport>();
        var permanent = new List<SendFailure>();
        var pending = batch;
        for (var attempt = 1; attempt <= MaxSendAttempts && pending.Length > 0; attempt++)
        {
            var failures = await transport.SendAsync(pending, Token);
            permanent.AddRange(failures.Where(failure => failure.IsPermanent));
            var retry = failures.Where(
                failure => !failure.IsPermanent).Select(failure => failure.MessageId).ToHashSet();
            pending = [.. pending.Where(envelope => retry.Contains(envelope.MessageId))];
        }

        Assert.Empty(pending);
        return permanent;
    }

    private static ContractProbe Probe(IMessagingContractHost host) =>
        host.Services.GetRequiredService<ContractProbe>();

    private Task WaitAsync(IMessagingContractHost host, Func<IReadOnlyList<ProbeCall>, bool> isDone) =>
        Probe(host).WaitUntilAsync(isDone, DeliveryTimeout, Token);

    private Task<IMessagingContractHost> StartAsync(bool isBetaSubscribedToHappened = false) =>
        StartHostAsync(
            services =>
            {
                services.AddSingleton(new ContractProbe());
                services.AddMessaging(Alpha, m =>
                {
                    m.On<ContractHappened>().HandleWith<AlphaHandler>();
                    UseStores(m);
                });
                services.AddMessaging(Beta, m =>
                {
                    if (isBetaSubscribedToHappened)
                    {
                        m.On<ContractHappened>().HandleWith<BetaHandler>();
                    }
                    else
                    {
                        m.On<ContractOtherHappened>().HandleWith<BetaHandler>();
                    }

                    UseStores(m);
                });
            },
            Token);

    private static MessageEnvelope Happened(string text, int sequence) =>
        Envelope(HappenedType, new ContractHappened(text, sequence));

    private static MessageEnvelope OtherHappened(string text) =>
        Envelope(OtherHappenedType, new ContractOtherHappened(text));

    private static MessageEnvelope Envelope<TEvent>(string type, TEvent message) => new()
    {
        MessageId = Guid.CreateVersion7(),
        Type = type,
        Source = "contract",
        OccurredAt = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero),
        Body = JsonSerializer.SerializeToUtf8Bytes(message, JsonSerializerOptions.Web),
    };

    private sealed record ContractRejectedError() : DomainError("contract.rejected");
}
