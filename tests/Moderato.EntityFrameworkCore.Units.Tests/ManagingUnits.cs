using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Units.Tests.Fixtures;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;
using Moderato.Testing.Integration;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.EntityFrameworkCore.Units.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ManagingUnits(
    TestSqlServer sqlServer
) : IAsyncLifetime
{
    private static readonly UnitSlug Core = UnitSlug.From("core");
    private static readonly UnitSlug Studio = UnitSlug.From("studio");

    private readonly FakeTimeProvider _time = new();
    private TestDatabase? _database;
    private ServiceProvider? _services;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _database = await sqlServer.CreateDatabaseAsync(
            "units",
            async (connectionString, ct) =>
            {
                await using var db = TenantBoardDbContext.Create(TestUnits.Acme, unit: null, connectionString);
                await db.Database.EnsureCreatedAsync(ct);
            },
            Cancellation);
        _services = Services(units => units.FreeOldSlugsAfter(TimeSpan.FromDays(30)));
    }

    public async ValueTask DisposeAsync()
    {
        if (_services is not null)
            await _services.DisposeAsync();
        if (_database is not null)
            await _database.DisposeAsync();
    }

    private ServiceProvider Services(Action<UnitTreeBuilder>? configure) => new ServiceCollection()
        .AddModeratoMultiTenancy()
        .AddModeratoUnits()
        .AddUnitTree<TenantBoardDbContext>(configure)
        .AddSingleton<TimeProvider>(_time)
        .AddDbContext<TenantBoardDbContext>(options => options
            .UseSqlServer(_database!.ConnectionString).UseTenantIsolation().UseUnitIsolation())
        .BuildServiceProvider();

    private async Task<T> RunAsync<T>(
        Func<IServiceProvider, Task<T>> work,
        UnitPath? unit = null,
        TenantId? tenant = null)
    {
        await using var scope = _services!.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenant ?? TestUnits.Acme);
        if (unit is not null)
            scope.ServiceProvider.GetRequiredService<UnitContextAccessor>().Set(unit);
        return await work(scope.ServiceProvider);
    }

    private Task<T> UnitsAsync<T>(Func<IUnits, Task<T>> work, TenantId? tenant = null) =>
        RunAsync(services => work(services.GetRequiredService<IUnits>()), tenant: tenant);

    private Task<UnitTree> TreeAsync() =>
        RunAsync(async services => await services.GetRequiredService<IUnitTree>().GetAsync(Cancellation));

    private async Task<UnitId> CreatedAsync(Unit unit)
    {
        var created = await UnitsAsync(units => units.CreateAsync(unit, Cancellation));
        Assert.True(created.IsSuccess);
        return unit.Id;
    }

    private Workspace NewWorkspace(UnitSlug slug) => new() { Id = UnitId.New(_time), Slug = slug, Name = " Core " };

    private Project NewProject(UnitId workspace, UnitSlug slug) =>
        new() { Id = UnitId.New(_time), ParentId = workspace, Slug = slug, Name = "Studio" };

    private Task<int> WriteItemAsync(UnitId workspace, UnitId project) => RunAsync(
        services =>
        {
            var db = services.GetRequiredService<TenantBoardDbContext>();
            db.Add(new Item());
            return db.SaveChangesAsync(Cancellation);
        },
        UnitPath.Of<Workspace>(workspace).Then<Project>(project));

    [Fact]
    public async Task Creates_a_unit_with_a_slug_that_is_unique_within_its_parent()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        var labs = await CreatedAsync(NewWorkspace(UnitSlug.From("labs")));
        await CreatedAsync(NewProject(core, Studio));
        await CreatedAsync(NewProject(labs, Studio));

        var again = await UnitsAsync(units => units.CreateAsync(NewProject(core, Studio), Cancellation));
        var elsewhere = await UnitsAsync(
            units => units.CreateAsync(NewWorkspace(Core), Cancellation),
            TestUnits.Globex);

        Assert.True(again.Error is UnitSlugTakenError);
        Assert.True(elsewhere.IsSuccess);
        Assert.Equal("Core", (await TreeAsync()).Find(core)?.Name);
    }

    [Fact]
    public async Task Refuses_a_unit_below_one_that_does_not_exist_or_is_archived()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        AssertDone(await UnitsAsync(units => units.ArchiveAsync(core, Cancellation)));

        var nowhere = await UnitsAsync(
            units => units.CreateAsync(NewProject(UnitId.New(_time), Studio), Cancellation));
        var archived = await UnitsAsync(units => units.CreateAsync(NewProject(core, Studio), Cancellation));

        Assert.True(nowhere.Error is UnitNotFoundError);
        Assert.True(archived.Error is UnitArchivedError);
    }

    [Fact]
    public async Task Keeps_the_old_slug_after_a_rename_until_it_is_free()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        var renamed = await UnitsAsync(
            units => units.RenameAsync(core, UnitSlug.From("engine"), "Engine", Cancellation));

        var taken = await UnitsAsync(units => units.CreateAsync(NewWorkspace(Core), Cancellation));
        var found = (await TreeAsync()).FindBySlug(typeof(Workspace), null, Core, _time.GetUtcNow());
        _time.Advance(TimeSpan.FromDays(31));
        var next = await CreatedAsync(NewWorkspace(Core));

        Assert.True(renamed.IsSuccess);
        Assert.True(taken.Error is UnitSlugTakenError);
        Assert.Equal((core, "engine"), (found?.Id, found?.Slug.Value));
        Assert.Equal(next, (await TreeAsync()).FindBySlug(typeof(Workspace), null, Core, _time.GetUtcNow())?.Id);
    }

    [Fact]
    public async Task Goes_back_to_its_own_old_slug()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        AssertDone(await UnitsAsync(units => units.RenameAsync(core, UnitSlug.From("engine"), "Engine", Cancellation)));

        var back = await UnitsAsync(units => units.RenameAsync(core, Core, "Core", Cancellation));

        Assert.True(back.IsSuccess);
        Assert.Equal(["engine"], (await TreeAsync()).Find(core)!.FormerSlugs.Select(former => former.Slug.Value));
    }

    [Fact]
    public async Task An_app_that_renames_says_what_happens_to_the_old_slug()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        await using var undecided = Services(configure: null);
        await using var scope = undecided.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TestUnits.Acme);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider
            .GetRequiredService<IUnits>().RenameAsync(core, UnitSlug.From("engine"), "Engine", Cancellation));

        Assert.Contains("ReserveOldSlugs()", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Archiving_makes_the_units_below_read_only_and_hidden_until_the_restore()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        var studio = await CreatedAsync(NewProject(core, Studio));
        var before = await CreatedAsync(NewProject(core, UnitSlug.From("before")));
        AssertDone(await UnitsAsync(units => units.ArchiveAsync(before, Cancellation)));

        var archived = await UnitsAsync(units => units.ArchiveAsync(core, Cancellation));
        var refused = await Assert.ThrowsAsync<UnitArchivedException>(() => WriteItemAsync(core, studio));
        var hidden = await VisibleProjectsAsync();
        var below = await UnitsAsync(units => units.RestoreAsync(studio, Cancellation));
        var restored = await UnitsAsync(units => units.RestoreAsync(core, Cancellation));

        Assert.True(archived.IsSuccess);
        Assert.Equal(studio, refused.UnitId);
        Assert.Empty(hidden);
        Assert.True(below.Error is UnitArchivedError);
        Assert.True(restored.IsSuccess);
        Assert.Equal([studio], await VisibleProjectsAsync());
        Assert.Equal(1, await WriteItemAsync(core, studio));
        await Assert.ThrowsAsync<UnitArchivedException>(() => WriteItemAsync(core, before));
    }

    [Fact]
    public async Task The_data_of_an_archived_unit_can_be_read_but_not_changed_in_bulk_either()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        var studio = await CreatedAsync(NewProject(core, Studio));
        await WriteItemAsync(core, studio);
        AssertDone(await UnitsAsync(units => units.ArchiveAsync(core, Cancellation)));
        var inStudio = UnitPath.Of<Workspace>(core).Then<Project>(studio);

        var items = await RunAsync(services => ItemsOf(services).CountAsync(Cancellation), inStudio);

        Assert.Equal(1, items);
        await Assert.ThrowsAsync<UnitArchivedException>(() => RunAsync(
            services => ItemsOf(services).ExecuteUpdateAsync(
                set => set.SetProperty(item => item.Text, "Changed"),
                Cancellation),
            inStudio));
        await Assert.ThrowsAsync<UnitArchivedException>(
            () => RunAsync(services => ItemsOf(services).ExecuteDeleteAsync(Cancellation), inStudio));
        await Assert.ThrowsAsync<UnitArchivedException>(() => RunAsync(
            services =>
            {
                var db = services.GetRequiredService<TenantBoardDbContext>();
                db.Add(new Item());
#pragma warning disable CA1849 // The synchronous save is the case under test.
                return Task.FromResult(db.SaveChanges());
#pragma warning restore CA1849
            },
            inStudio));
    }

    [Fact]
    public async Task A_list_over_units_leaves_the_archived_ones_out()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        var studio = await CreatedAsync(NewProject(core, Studio));
        var website = await CreatedAsync(NewProject(core, UnitSlug.From("website")));
        await WriteItemAsync(core, studio);
        await WriteItemAsync(core, website);
        AssertDone(await UnitsAsync(units => units.ArchiveAsync(website, Cancellation)));

        Assert.Equal(1, await ItemsBelowAsync(core));
        AssertDone(await UnitsAsync(units => units.ArchiveAsync(core, Cancellation)));
        Assert.Equal(2, await ItemsBelowAsync(core));   // someone who opens the archived workspace itself reads on
    }

    [Fact]
    public async Task Two_renames_at_the_same_time_do_not_overwrite_each_other()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        await using var first = _services!.CreateAsyncScope();
        first.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TestUnits.Acme);
        await first.ServiceProvider.GetRequiredService<TenantBoardDbContext>().FindAsync<Workspace>(
            [core],
            Cancellation);
        AssertDone(await UnitsAsync(units => units.RenameAsync(core, UnitSlug.From("second"), "Second", Cancellation)));

        var late = await first.ServiceProvider.GetRequiredService<IUnits>().RenameAsync(
            core,
            UnitSlug.From("first"),
            "First",
            Cancellation);

        Assert.True(late.Error is ConcurrencyConflictError);
    }

    private static void AssertDone<TError>(Result<TError> result)
        where TError : notnull =>
        Assert.True(result.IsSuccess);

    private static DbSet<Item> ItemsOf(IServiceProvider services) =>
        services.GetRequiredService<TenantBoardDbContext>().Items;

    private Task<int> ItemsBelowAsync(UnitId workspace) => RunAsync(
        async services =>
        {
            var tree = await services.GetRequiredService<IUnitTree>().GetAsync(Cancellation);
            return await ItemsOf(services).AcrossUnits(VisibleUnits.Everywhere(tree).Below<Workspace>())
                .CountAsync(Cancellation);
        },
        UnitPath.Of<Workspace>(workspace));

    private Task<List<UnitId>> VisibleProjectsAsync() => RunAsync(async services =>
    {
        var tree = await services.GetRequiredService<IUnitTree>().GetAsync(Cancellation);
        return await services.GetRequiredService<TenantBoardDbContext>().Set<Project>()
            .WhereVisible(VisibleUnits.Everywhere(tree))
            .Select(project => project.Id)
            .ToListAsync(Cancellation);
    });
}
