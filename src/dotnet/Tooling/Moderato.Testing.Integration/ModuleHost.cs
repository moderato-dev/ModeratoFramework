using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Testing.Integration;

/// <summary>
/// A running host of one module (<see cref="ModuleHostBuilder"/>): an in-memory test server with the module's endpoints
/// under its prefix, the clock the test controls, and the background work (relay, jobs) a test runs by hand.
/// </summary>
public sealed class ModuleHost : IAsyncDisposable
{
    private static readonly JsonSerializerOptions WireFormat = CreateWireFormat();

    private static JsonSerializerOptions CreateWireFormat()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            RespectRequiredConstructorParameters = true,
            RespectNullableAnnotations = true
        };
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }

    private readonly WebApplication _app;

    internal ModuleHost(WebApplication app, FakeTimeProvider time)
    {
        _app = app;
        Time = time;
    }

    /// <summary>The host's clock. Set it (<c>SetUtcNow</c>) in each test that depends on it.</summary>
    public FakeTimeProvider Time { get; }

    /// <summary>The host's services.</summary>
    public IServiceProvider Services => _app.Services;

    /// <summary>
    /// The in-memory job adapter: <c>Jobs.AdvanceAsync(duration, Time.Advance, ct)</c> moves the clock and runs what
    /// falls due.
    /// </summary>
    public InMemoryJobs Jobs => Services.GetRequiredService<InMemoryJobs>();

    /// <summary>One relay pass (<see cref="OutboxRelay.RelayOnceAsync"/>): the module's committed outbox messages to
    /// their subscribers. The relay deletes what it sent: read the outbox before.</summary>
    /// <param name="cancellationToken">Cancels the pass.</param>
    /// <returns>The number of messages relayed.</returns>
    public Task<int> RelayAsync(CancellationToken cancellationToken) =>
        Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(cancellationToken);

    /// <summary>Creates a client signed in as the user built from <see cref="TestUser.Default"/>.</summary>
    /// <param name="user">Describes the user: <c>user =>
    /// user.WithId("u1").InTenant(acmeId).WithPermissions("accounts.open")</c>.</param>
    /// <returns>The client; dispose it.</returns>
    public HttpClient CreateClientAs(Func<TestUser, TestUser> user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return CreateClientAs(user(TestUser.Default));
    }

    /// <summary>Creates a client signed in as <paramref name="user"/>.</summary>
    /// <param name="user">The user.</param>
    /// <returns>The client; dispose it.</returns>
    public HttpClient CreateClientAs(TestUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var client = _app.GetTestClient();
        user.ApplyTo(client);
        return client;
    }

    /// <summary>Creates a client without a user: protected endpoints answer 401.</summary>
    /// <returns>The client; dispose it.</returns>
    public HttpClient CreateAnonymousClient() => _app.GetTestClient();

    /// <summary>Runs <paramref name="work"/> in a scope of <paramref name="tenant"/>, as a request of that tenant
    /// would.</summary>
    /// <returns>What <paramref name="work"/> returns.</returns>
    public async Task<T> InTenantAsync<T>(string tenant, Func<IServiceProvider, Task<T>> work)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenant);
        ArgumentNullException.ThrowIfNull(work);
        await using var scope = Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenant, null));
        return await work(scope.ServiceProvider).ConfigureAwait(false);
    }

    /// <summary>As the overload with a tenant, for an event published outside a tenant: every event of a single-tenant
    /// app.</summary>
    /// <returns>One result per subscription of the event.</returns>
    /// <exception cref="InvalidOperationException">No subscription of the host wants the event.</exception>
    public Task<IReadOnlyList<DeliveryResult>> DeliverAsync<TEvent>(
        TEvent integrationEvent,
        CancellationToken cancellationToken)
        where TEvent : class, IIntegrationEvent<TEvent> =>
        DeliverAsync(integrationEvent, Guid.CreateVersion7(Time.GetUtcNow()), cancellationToken);

    /// <summary>As the overload without a message id; the same id twice is a redelivery the inbox answers as a
    /// duplicate.</summary>
    /// <returns>One result per subscription of the event.</returns>
    /// <exception cref="InvalidOperationException">No subscription of the host wants the event.</exception>
    public async Task<IReadOnlyList<DeliveryResult>> DeliverAsync<TEvent>(
        TEvent integrationEvent,
        Guid messageId,
        CancellationToken cancellationToken)
        where TEvent : class, IIntegrationEvent<TEvent>
    {
        await using var scope = Services.CreateAsyncScope();
        return await DeliverWithHeadersAsync(
            integrationEvent,
            scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture(),
            messageId,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Delivers an integration event another module publishes to this host's subscriptions, through the
    /// message pump (inbox, restored tenant context): the publisher module is not installed.</summary>
    /// <returns>One result per subscription of the event.</returns>
    /// <exception cref="InvalidOperationException">No subscription of the host wants the event.</exception>
    public Task<IReadOnlyList<DeliveryResult>> DeliverAsync<TEvent>(
        TEvent integrationEvent,
        string tenant,
        CancellationToken cancellationToken)
        where TEvent : class, IIntegrationEvent<TEvent> =>
        DeliverAsync(integrationEvent, tenant, Guid.CreateVersion7(Time.GetUtcNow()), cancellationToken);

    /// <summary>As the overload without a message id; the same id twice is a redelivery the inbox answers as a
    /// duplicate.</summary>
    /// <returns>One result per subscription of the event.</returns>
    /// <exception cref="InvalidOperationException">No subscription of the host wants the event.</exception>
    public async Task<IReadOnlyList<DeliveryResult>> DeliverAsync<TEvent>(
        TEvent integrationEvent,
        string tenant,
        Guid messageId,
        CancellationToken cancellationToken)
        where TEvent : class, IIntegrationEvent<TEvent>
    {
        var headers = await InTenantAsync(
            tenant,
            services => Task.FromResult(
                services.GetRequiredService<IContextPropagator>().Capture())).ConfigureAwait(false);
        return await DeliverWithHeadersAsync(integrationEvent, headers, messageId, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<DeliveryResult>> DeliverWithHeadersAsync<TEvent>(
        TEvent integrationEvent,
        IReadOnlyDictionary<string, string> headers,
        Guid messageId,
        CancellationToken cancellationToken)
        where TEvent : class, IIntegrationEvent<TEvent>
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var subscriptions = Services.GetRequiredService<IMessagingRegistry>().SubscriptionsFor(TEvent.MessageType);
        if (subscriptions.Count == 0)
        {
            throw new InvalidOperationException(
                $"No subscription of this host wants {TEvent.MessageType}: subscribe a module with "
                + $"m.On<{typeof(TEvent).Name}>().HandleWith<...>().");
        }

        var envelope = new MessageEnvelope
        {
            MessageId = messageId,
            Type = TEvent.MessageType,
            Source = TEvent.MessageType.IndexOf('.', StringComparison.Ordinal) is var dot and > 0
                ? TEvent.MessageType[..dot]
                : TEvent.MessageType,
            OccurredAt = Time.GetUtcNow(),
            // The messaging package's wire format (its MessageSerializer): null in a non-nullable member throws, as
            // Publish does.
            Body = JsonSerializer.SerializeToUtf8Bytes(integrationEvent, WireFormat),
            Headers = headers,
        };
        var pump = Services.GetRequiredService<IMessagePump>();
        var results = new List<DeliveryResult>(subscriptions.Count);
        foreach (var subscription in subscriptions)
        {
            results.Add(
                await pump.DeliverAsync(subscription.Name, envelope, 1, cancellationToken).ConfigureAwait(false));
        }

        return results;
    }

    /// <summary>Stops the host.</summary>
    /// <returns>A task that completes when the host is gone.</returns>
    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync().ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);
    }
}
