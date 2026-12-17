using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Testing.Integration;

/// <summary>
/// A running host of one module (<see cref="ModuleHostBuilder"/>): an in-memory test server with the module's endpoints under its
/// prefix, the clock the test controls, and the background work (relay, jobs) a test runs by hand.
/// </summary>
public sealed class ModuleHost : IAsyncDisposable
{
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
    /// The in-memory job adapter: <c>Jobs.AdvanceAsync(duration, Time.Advance, ct)</c> moves the clock and runs what falls due.
    /// </summary>
    public InMemoryJobs Jobs => Services.GetRequiredService<InMemoryJobs>();

    /// <summary>
    /// One relay pass (<see cref="OutboxRelay.RelayOnceAsync"/>): the module's committed outbox messages to their subscribers.
    /// The relay deletes what it sent: read the outbox before.
    /// </summary>
    /// <param name="cancellationToken">Cancels the pass.</param>
    /// <returns>The number of messages relayed.</returns>
    public Task<int> RelayAsync(CancellationToken cancellationToken) =>
        Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(cancellationToken);

    /// <summary>Creates a client signed in as the user built from <see cref="TestUser.Default"/>.</summary>
    /// <param name="user">Describes the user: <c>user => user.WithId("u1").InTenant("acme").WithPermissions("accounts.open")</c>.</param>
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

    /// <summary>Runs <paramref name="work"/> in a scope of <paramref name="tenant"/>, as a request of that tenant would.</summary>
    /// <typeparam name="T">The result.</typeparam>
    /// <param name="tenant">The tenant id.</param>
    /// <param name="work">The work, with the scope's services.</param>
    /// <returns>What <paramref name="work"/> returns.</returns>
    public async Task<T> InTenantAsync<T>(string tenant, Func<IServiceProvider, Task<T>> work)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenant);
        ArgumentNullException.ThrowIfNull(work);
        await using var scope = Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.From(tenant));
        return await work(scope.ServiceProvider).ConfigureAwait(false);
    }

    /// <summary>Stops the host.</summary>
    /// <returns>A task that completes when the host is gone.</returns>
    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync().ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);
    }
}
