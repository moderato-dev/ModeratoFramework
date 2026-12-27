using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;
using Moderato.Testing.Integration;
using Moderato.Units.Abstractions;
using Moderato.Units.EntityFrameworkCore.Tests.Fixtures;
using Moderato.Units.Primitives;

namespace Moderato.Units.EntityFrameworkCore.Tests;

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

    // As a use case does: load, change, save.
    private Task<Result<SaveUnitError>> ChangeAsync<TUnit>(UnitId id, Action<TUnit> change)
        where TUnit : Unit =>
        RunAsync(async services =>
        {
            var units = services.GetRequiredService<IUnitRepository<TUnit>>();
            var unit = (await units.GetAsync(id, Cancellation))!;
            change(unit);
            return await units.SaveAsync(unit, Cancellation);
        });

    private Task<Result<SaveUnitError>> RenameAsync(UnitId workspace, string slug, string name) =>
        ChangeAsync<Workspace>(workspace, unit => AssertDone(unit.Rename(UnitSlug.From(slug), name)));

    private async Task ArchiveAsync<TUnit>(UnitId id)
        where TUnit : Unit =>
        AssertDone(await ChangeAsync<TUnit>(id, unit => AssertDone(unit.Archive(_time))));

    private Task<Result<UnitSlugTakenError>> AddAsync<TUnit>(TUnit unit, TenantId? tenant = null)
        where TUnit : Unit =>
        RunAsync(services => services.GetRequiredService<IUnitRepository<TUnit>>().AddAsync(unit, Cancellation),
            tenant: tenant);

    private Task<T> WorkspacesAsync<T>(Func<IUnitRepository<Workspace>, Task<T>> work, TenantId? tenant = null) =>
        RunAsync(services => work(services.GetRequiredService<IUnitRepository<Workspace>>()), tenant: tenant);

    private Task<T> ProjectsAsync<T>(Func<IUnitRepository<Project>, Task<T>> work) =>
        RunAsync(services => work(services.GetRequiredService<IUnitRepository<Project>>()));

    private Task<UnitTree> TreeAsync() =>
        RunAsync(async services => await services.GetRequiredService<IUnitTree>().GetAsync(Cancellation));

    private async Task<UnitId> CreatedAsync<TUnit>(TUnit unit)
        where TUnit : Unit
    {
        AssertDone(await AddAsync(unit));
        return unit.Id;
    }

    private Workspace NewWorkspace(UnitSlug slug) => new(UnitId.New(_time), slug, "Core");

    private Project NewProject(UnitId workspace, UnitSlug slug) =>
        new(UnitId.New(_time), workspace, slug, "Studio");

    private Task<int> WriteItemAsync(UnitId workspace, UnitId project) => RunAsync(
        services =>
        {
            var db = services.GetRequiredService<TenantBoardDbContext>();
            db.Add(new Item());
            return db.SaveChangesAsync(Cancellation);
        },
        UnitPath.Of<Workspace>(workspace).Then<Project>(project));

    [Fact]
    public async Task A_slug_is_unique_within_the_parent()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        var labs = await CreatedAsync(NewWorkspace(UnitSlug.From("labs")));
        await CreatedAsync(NewProject(core, Studio));

        Assert.True(await WorkspacesAsync(units => units.SlugExistsAsync(Core, Cancellation)));
        Assert.False(await WorkspacesAsync(units => units.SlugExistsAsync(Core, Cancellation), TestUnits.Globex));
        Assert.True(await ProjectsAsync(units => units.SlugExistsBelowAsync(core, Studio, Cancellation)));
        Assert.False(await ProjectsAsync(units => units.SlugExistsBelowAsync(labs, Studio, Cancellation)));
        await CreatedAsync(NewProject(labs, Studio));
        Assert.True((await AddAsync(NewWorkspace(Core), TestUnits.Globex)).IsSuccess);
        Assert.Equal("Core", (await TreeAsync()).Find(core)?.Name);
    }

    [Fact]
    public async Task Two_requests_that_take_a_slug_at_the_same_moment_give_one_unit_and_one_slug_error()
    {
        await using var first = AcmeScope();
        await using var second = AcmeScope();
        var ofFirst = first.ServiceProvider.GetRequiredService<IUnitRepository<Workspace>>();
        var ofSecond = second.ServiceProvider.GetRequiredService<IUnitRepository<Workspace>>();
        Assert.False(await ofFirst.SlugExistsAsync(Core, Cancellation));
        Assert.False(await ofSecond.SlugExistsAsync(Core, Cancellation));

        var added = await ofFirst.AddAsync(NewWorkspace(Core), Cancellation);
        var refused = await ofSecond.AddAsync(NewWorkspace(Core), Cancellation);

        Assert.True(added.IsSuccess);
        Assert.Equal(new UnitSlugTakenError(Core), refused.Error);
    }

    [Fact]
    public async Task A_rename_to_a_slug_that_was_taken_at_the_same_moment_gives_the_slug_error()
    {
        var labs = await CreatedAsync(NewWorkspace(UnitSlug.From("labs")));
        await CreatedAsync(NewWorkspace(Core));

        var renamed = await RenameAsync(labs, "core", "Core");

        Assert.True(renamed.Error is UnitSlugTakenError);
    }

    [Fact]
    public async Task The_question_whether_a_slug_exists_names_the_parent_of_a_unit_that_has_one()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => ProjectsAsync(units => units.SlugExistsAsync(Studio, Cancellation)));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => WorkspacesAsync(units => units.SlugExistsBelowAsync(UnitId.New(_time), Core, Cancellation)));
    }

    [Fact]
    public async Task A_loaded_unit_knows_whether_it_is_archived_itself_or_with_a_unit_above_it()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        var studio = await CreatedAsync(NewProject(core, Studio));
        Assert.False(await ProjectsAsync(async units => (await units.GetAsync(studio, Cancellation))!.IsArchived));

        await ArchiveAsync<Workspace>(core);

        var workspace = await WorkspacesAsync(units => units.GetAsync(core, Cancellation));
        var project = await ProjectsAsync(units => units.GetAsync(studio, Cancellation));
        Assert.True(workspace!.IsArchived);
        Assert.True(project!.IsArchived);
        Assert.Null(project.ArchivedAt);
        Assert.True(project.Rename(Studio, "Studio").Error is UnitArchivedError);
        Assert.Null(await WorkspacesAsync(units => units.GetAsync(UnitId.New(_time), Cancellation)));
        Assert.Null(await WorkspacesAsync(units => units.GetAsync(studio, Cancellation)));   // a project
    }

    [Fact]
    public async Task Keeps_the_old_slug_after_a_rename_until_it_is_free()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        var renamed = await RenameAsync(core, "engine", "Engine");

        var taken = await WorkspacesAsync(units => units.SlugExistsAsync(Core, Cancellation));
        var found = (await TreeAsync()).FindBySlug(typeof(Workspace), null, Core, _time.GetUtcNow());
        _time.Advance(TimeSpan.FromDays(31));
        var next = await CreatedAsync(NewWorkspace(Core));

        Assert.True(renamed.IsSuccess);
        Assert.True(taken);
        Assert.Equal((core, "engine"), (found?.Id, found?.Slug.Value));
        Assert.Equal(next, (await TreeAsync()).FindBySlug(typeof(Workspace), null, Core, _time.GetUtcNow())?.Id);
    }

    [Fact]
    public async Task Goes_back_to_its_own_old_slug()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        AssertDone(await RenameAsync(core, "engine", "Engine"));

        var taken = await WorkspacesAsync(async units =>
            await units.SlugExistsBesideAsync((await units.GetAsync(core, Cancellation))!, Core, Cancellation));
        var back = await RenameAsync(core, "core", "Core");

        Assert.False(taken);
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

        var units = scope.ServiceProvider.GetRequiredService<IUnitRepository<Workspace>>();
        var workspace = (await units.GetAsync(core, Cancellation))!;
        AssertDone(workspace.Rename(UnitSlug.From("engine"), "Engine"));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => units.SaveAsync(workspace, Cancellation));

        Assert.Contains("ReserveOldSlugs()", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Archiving_makes_the_units_below_read_only_and_hidden_until_the_restore()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        var studio = await CreatedAsync(NewProject(core, Studio));
        var before = await CreatedAsync(NewProject(core, UnitSlug.From("before")));
        await ArchiveAsync<Project>(before);

        await ArchiveAsync<Workspace>(core);
        var refused = await Assert.ThrowsAsync<UnitArchivedException>(() => WriteItemAsync(core, studio));
        var hidden = await VisibleProjectsAsync();
        var below = (await ProjectsAsync(units => units.GetAsync(studio, Cancellation)))!.Restore();
        var restored = await ChangeAsync<Workspace>(core, unit => AssertDone(unit.Restore()));

        Assert.Equal(studio, refused.UnitId);
        Assert.Empty(hidden);
        Assert.Equal(new UnitArchivedError(core), below.Error);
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
        await ArchiveAsync<Workspace>(core);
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
        await ArchiveAsync<Project>(website);

        Assert.Equal(1, await ItemsBelowAsync(core));
        await ArchiveAsync<Workspace>(core);
        Assert.Equal(2, await ItemsBelowAsync(core));   // someone who opens the archived workspace itself reads on
    }

    [Fact]
    public async Task Two_renames_at_the_same_time_do_not_overwrite_each_other()
    {
        var core = await CreatedAsync(NewWorkspace(Core));
        await using var first = AcmeScope();
        var units = first.ServiceProvider.GetRequiredService<IUnitRepository<Workspace>>();
        var workspace = (await units.GetAsync(core, Cancellation))!;
        AssertDone(workspace.Rename(UnitSlug.From("first"), "First"));
        AssertDone(await RenameAsync(core, "second", "Second"));

        var late = await units.SaveAsync(workspace, Cancellation);

        Assert.True(late.Error is ConcurrencyConflictError);
    }

    private AsyncServiceScope AcmeScope()
    {
        var scope = _services!.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TestUnits.Acme);
        return scope;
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
