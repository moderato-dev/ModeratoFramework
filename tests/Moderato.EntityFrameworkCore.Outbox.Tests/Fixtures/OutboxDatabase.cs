using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.Contract;
using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Outbox.Tests.Fixtures;

/// <summary>A test class's database with the orders and shipping schemas, migrated with the package's DDL.</summary>
public sealed class OutboxDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public string ConnectionString => Database.ConnectionString;

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        TestMigrations.RunAsync(connectionString, cancellationToken);

    /// <summary>The orders module's stores over this database, without the messaging runtime.</summary>
    public OrdersStores CreateOrdersStores(TimeProvider time, IOutboxSignal? signal = null) =>
        new(ConnectionString, time, signal ?? new CountingOutboxSignal());
}

/// <summary>Counts <see cref="IOutboxSignal.Notify"/> calls.</summary>
public sealed class CountingOutboxSignal : IOutboxSignal
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public void Notify() => Interlocked.Increment(ref _count);
}

/// <summary>
/// DI for the orders module with only the EF Core stores registered: every <c>OpenStore</c> is a new scope (a new
/// DbContext), like a request or a relay pass.
/// </summary>
public sealed class OrdersStores : IDeadLettersFixture, IInboxStoreFixture
{
    public const string Module = "orders";

    private readonly ServiceProvider _services;
    private readonly ConcurrentDictionary<object, AsyncServiceScope> _scopes = new(ReferenceEqualityComparer.Instance);

    public OrdersStores(string connectionString, TimeProvider time, IOutboxSignal signal)
    {
        Signal = signal;
        var services = new ServiceCollection();
        services.AddSingleton(time);
        services.AddSingleton(signal);
        services.AddDbContext<OrdersDbContext>(options => options.UseSqlServer(connectionString));
        services.AddEntityFrameworkOutbox<OrdersDbContext>(Module);
        _services = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public IOutboxSignal Signal { get; }

    public IOutboxStore OpenStore() => Open<IOutboxStore>();

    public IDeadLetters OpenDeadLetters()
    {
        var scope = _services.CreateAsyncScope();
        var letters = scope.ServiceProvider.GetServices<IDeadLetters>().Single();
        _scopes[letters] = scope;
        return letters;
    }

    IInboxStore IInboxStoreFixture.OpenStore() => Open<IInboxStore>();

    public IInboxStore OpenInbox() => Open<IInboxStore>();

    /// <summary>A new unit of work: its DbContext and the module's stores in the same scope.</summary>
    public (OrdersDbContext Db, IOutboxStore Outbox, IInboxStore Inbox) OpenUnitOfWork()
    {
        var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        _scopes[db] = scope;
        return (
            db,
            scope.ServiceProvider.GetRequiredKeyedService<IOutboxStore>(Module),
            scope.ServiceProvider.GetRequiredKeyedService<IInboxStore>(Module));
    }

    public IOutboxUnitOfWork UnitOfWorkOf(OrdersDbContext db) =>
        _scopes[db].ServiceProvider.GetRequiredKeyedService<IOutboxUnitOfWork>(Module);

    public Task CommitAsync(IOutboxStore store) =>
        _scopes[store].ServiceProvider.GetRequiredService<OrdersDbContext>().SaveChangesAsync(
            TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync()
    {
        foreach (var scope in _scopes.Values.Distinct())
            await scope.DisposeAsync();
        await _services.DisposeAsync();
    }

    private T Open<T>()
        where T : notnull
    {
        var scope = _services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredKeyedService<T>(Module);
        _scopes[store] = scope;
        return store;
    }
}
