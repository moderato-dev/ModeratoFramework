using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Idempotency.Contract;
using Moderato.Idempotency.Abstractions;
using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Idempotency.Tests.Fixtures;

/// <summary>
/// The tests that need SQL Server share one <see cref="TestSqlServer"/>. A collection fixture, not an assembly fixture:
/// the fast tests of this project run without SQL Server or Docker.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

/// <summary>A test class's database with the orders schema, migrated with the packages' DDL.</summary>
public sealed class IdempotencyDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public string ConnectionString => Database.ConnectionString;

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        TestMigrations.RunAsync(connectionString, cancellationToken);
}

/// <summary>
/// DI for the orders module with only the EF Core idempotency store: every <see cref="OpenStore"/> is a new scope (a
/// new DbContext), like a request.
/// </summary>
public sealed class OrdersIdempotency : ITransactionalIdempotencyStoreFixture
{
    private readonly string _connectionString;
    private readonly ServiceProvider _services;
    private readonly ConcurrentDictionary<IIdempotencyStore, AsyncServiceScope> _scopes = new(
        ReferenceEqualityComparer.Instance);

    public OrdersIdempotency(string connectionString, TimeProvider time)
    {
        _connectionString = connectionString;
        var services = new ServiceCollection();
        services.AddSingleton(time);
        services.AddDbContext<OrdersDbContext>(options => options.UseSqlServer(connectionString));
        services.AddEntityFrameworkIdempotency<OrdersDbContext>(OrdersDbContext.Module);
        services.Configure<EntityFrameworkIdempotencyOptions>(
            options => options.LockTimeout = TimeSpan.FromMilliseconds(500));
        _services = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public IIdempotencyStore OpenStore()
    {
        var scope = _services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredKeyedService<IIdempotencyStore>(OrdersDbContext.Module);
        _scopes[store] = scope;
        return store;
    }

    public OrdersDbContext DbOf(IIdempotencyStore store) =>
        _scopes[store].ServiceProvider.GetRequiredService<OrdersDbContext>();

    public async Task MakeBusinessChangeAsync(IIdempotencyStore store, string marker)
    {
        var db = DbOf(store);
        db.Notes.Add(new NoteRow { Marker = marker });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    public async Task<bool> IsCommittedAsync(string marker) =>
        await Sql.CountCommittedAsync(_connectionString, "orders.Notes", "Marker = @marker", ("@marker", marker)) > 0;

    public async ValueTask EndUnitOfWorkAsync(IIdempotencyStore store)
    {
        if (_scopes.TryRemove(store, out var scope))
            await scope.DisposeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var scope in _scopes.Values)
            await scope.DisposeAsync();
        await _services.DisposeAsync();
    }
}
