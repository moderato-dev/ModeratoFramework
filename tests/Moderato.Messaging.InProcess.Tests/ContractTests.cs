using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.Contract;

namespace Moderato.Messaging.InProcess.Tests;

/// <summary>The in-process transport passes the transport contract.</summary>
public sealed class InProcessTransport : MessageTransportContract
{
    protected override async Task<IMessagingContractHost> StartHostAsync(
        Action<IServiceCollection> configureModules,
        CancellationToken cancellationToken)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        configureModules(builder.Services);
        builder.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));
        var host = builder.Build();
        await host.StartAsync(cancellationToken);
        return new ContractHost(host);
    }

    protected override void UseStores(ModuleMessagingBuilder messaging) => messaging.UseInMemoryStores();

    private sealed class ContractHost(
        IHost host
    ) : IMessagingContractHost
    {
        public IServiceProvider Services => host.Services;

        public async ValueTask DisposeAsync()
        {
            await host.StopAsync(CancellationToken.None);
            host.Dispose();
        }
    }
}

/// <summary>The in-memory outbox store passes the outbox store contract.</summary>
public sealed class AnInMemoryOutboxStore : OutboxStoreContract
{
    protected override Task<IOutboxStoreFixture> CreateFixtureAsync(FakeTimeProvider time) =>
        Task.FromResult<IOutboxStoreFixture>(new Fixture(new InMemoryOutboxStore(time)));

    // One shared store: memory has no units of work, every "scope" sees the same messages at once.
    private sealed class Fixture(
        InMemoryOutboxStore store
    ) : IOutboxStoreFixture
    {
        public IOutboxStore OpenStore() => store;

        public Task CommitAsync(IOutboxStore store) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>The in-memory dead letters pass the dead letters contract.</summary>
public sealed class InMemoryDeadLetters : DeadLettersContract
{
    protected override Task<IDeadLettersFixture> CreateFixtureAsync(FakeTimeProvider time) =>
        Task.FromResult<IDeadLettersFixture>(new Fixture(new InMemoryOutboxStore(time)));

    private sealed class Fixture(
        InMemoryOutboxStore store
    ) : IDeadLettersFixture
    {
        public IOutboxStore OpenStore() => store;

        public IDeadLetters OpenDeadLetters() => store;

        public Task CommitAsync(IOutboxStore store) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>The in-memory inbox store passes the inbox store contract.</summary>
public sealed class AnInMemoryInboxStore : InboxStoreContract
{
    protected override Task<IInboxStoreFixture> CreateFixtureAsync() =>
        Task.FromResult<IInboxStoreFixture>(new Fixture(new InMemoryInboxStore()));

    private sealed class Fixture(
        InMemoryInboxStore store
    ) : IInboxStoreFixture
    {
        public IInboxStore OpenStore() => store;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
