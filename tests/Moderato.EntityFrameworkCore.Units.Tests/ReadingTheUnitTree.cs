using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Units.Tests.Fixtures;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ReadingTheUnitTree(
    TestSqlServer sqlServer
) : IAsyncLifetime
{
    private TestDatabase? _database;
    private ServiceProvider? _services;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static UnitId NewId() => UnitId.From(Guid.CreateVersion7());

    public async ValueTask InitializeAsync()
    {
        _database = await sqlServer.CreateDatabaseAsync(
            "unit_tree",
            async (connectionString, ct) =>
            {
                await using var db = TenantBoardDbContext.Create(TestUnits.Acme, unit: null, connectionString);
                await db.Database.EnsureCreatedAsync(ct);
            },
            Cancellation);
        _services = new ServiceCollection()
            .AddModeratoMultiTenancy()
            .AddModeratoUnits()
            .AddUnitTree<TenantBoardDbContext>()
            .AddSingleton<TimeProvider>(new StoppedClock())
            .AddDbContext<TenantBoardDbContext>(options => options
                .UseSqlServer(_database.ConnectionString).UseTenantIsolation().UseUnitIsolation())
            .BuildServiceProvider();
    }

    public async ValueTask DisposeAsync()
    {
        if (_services is not null)
            await _services.DisposeAsync();
        if (_database is not null)
            await _database.DisposeAsync();
    }

    private async Task<T> InTenantAsync<T>(TenantId? tenant, Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = _services!.CreateAsyncScope();
        if (tenant is { } id)
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(id);
        return await work(scope.ServiceProvider);
    }

    private Task<UnitTree> TreeOfAsync(TenantId? tenant) => InTenantAsync(
        tenant,
        async services => await services.GetRequiredService<IUnitTree>().GetAsync(Cancellation));

    private Task<int> AddAsync(TenantId tenant, params Unit[] units) => InTenantAsync(tenant, services =>
    {
        var db = services.GetRequiredService<TenantBoardDbContext>();
        db.AddRange(units.AsEnumerable<object>());
        return db.SaveChangesAsync(Cancellation);
    });

    [Fact]
    public async Task Holds_the_units_of_its_own_tenant_with_their_parents()
    {
        var (acme, project, globex) = (NewId(), NewId(), NewId());
        await AddAsync(TestUnits.Acme, new Workspace { Id = acme }, new Project { Id = project, ParentId = acme });
        await AddAsync(TestUnits.Globex, new Workspace { Id = globex });

        var tree = await TreeOfAsync(TestUnits.Acme);

        Assert.Equal([project, acme], tree.WithAbove(project).Select(unit => unit.Id));
        Assert.Null(tree.Find(globex));
        Assert.NotNull((await TreeOfAsync(TestUnits.Globex)).Find(globex));
        Assert.Null((await TreeOfAsync(tenant: null)).Find(acme));
    }

    [Fact]
    public async Task Shows_a_saved_unit_at_once()
    {
        var workspace = NewId();
        var before = await TreeOfAsync(TestUnits.Acme);

        await AddAsync(TestUnits.Acme, new Workspace { Id = workspace });

        Assert.Null(before.Find(workspace));
        Assert.NotNull((await TreeOfAsync(TestUnits.Acme)).Find(workspace));
    }

    [Fact]
    public async Task Shows_a_moved_unit_after_evict()
    {
        var (from, to, project) = (NewId(), NewId(), NewId());
        await AddAsync(
            TestUnits.Acme,
            new Workspace { Id = from },
            new Workspace { Id = to },
            new Project { Id = project, ParentId = from });
        Assert.True((await TreeOfAsync(TestUnits.Acme)).IsAtOrBelow(project, from));

        await InTenantAsync(TestUnits.Acme, async services =>
        {
            var moved = await services.GetRequiredService<TenantBoardDbContext>().Set<Project>()
                .Where(unit => unit.Id == project)
                .ExecuteUpdateAsync(set => set.SetProperty(unit => unit.ParentId, to), Cancellation);
            services.GetRequiredService<IUnitTree>().Evict();
            return moved;
        });

        Assert.True((await TreeOfAsync(TestUnits.Acme)).IsAtOrBelow(project, to));
    }

    // Nothing gets older: only an eviction shows a change.
    private sealed class StoppedClock : TimeProvider
    {
        public override long GetTimestamp() => 0;
    }
}
