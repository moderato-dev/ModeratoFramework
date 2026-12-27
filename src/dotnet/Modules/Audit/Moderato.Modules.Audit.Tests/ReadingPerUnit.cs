using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.Messaging;
using Moderato.Modules.Audit.Contracts.Queries;
using Moderato.Modules.Audit.Contracts.Responses;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.Testing.Integration;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Audit.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ReadingPerUnit(
    AuditDatabase database
) : IClassFixture<AuditDatabase>
{
    private const string InvoiceChanges = "invoices.audit.read-changes";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_right_in_two_shops_shows_only_the_events_of_those_shops()
    {
        await using var app = await StartAsync(
            Shops.With((AuditApp.ReadChanges, [Shops.NorthShop, Shops.SouthShop])));
        var scope = await StoreOnePerUnitAsync(app);

        Assert.Equal(["north-shop", "south-shop"], await SearchAsync(app, scope));
        Assert.Equal(["north-shop", "south-shop"], await GetTreeAsync(app, scope));
    }

    [Fact]
    public async Task A_right_in_a_region_shows_the_events_of_its_shops_too()
    {
        await using var app = await StartAsync(Shops.With((AuditApp.ReadChanges, [Shops.North])));
        var scope = await StoreOnePerUnitAsync(app);

        Assert.Equal(["north", "north-shop"], await SearchAsync(app, scope));
    }

    [Fact]
    public async Task A_right_for_the_whole_tenant_shows_events_without_a_unit_too()
    {
        await using var app = await StartAsync(Shops.With((AuditApp.ReadChanges, [])));
        var scope = await StoreOnePerUnitAsync(app);

        Assert.Equal(["no-unit", "north", "north-shop", "south-shop"], await SearchAsync(app, scope));
    }

    [Fact]
    public async Task Each_module_has_shops_of_its_own()
    {
        await using var app = await StartAsync(
            Shops.With((AuditApp.ReadChanges, [Shops.NorthShop]), (InvoiceChanges, [Shops.SouthShop])));
        var scope = await StoreOnePerUnitAsync(app);
        await StoreAsync(app, scope, "invoice-north", Shops.NorthShop, "invoices");
        await StoreAsync(app, scope, "invoice-south", Shops.SouthShop, "invoices");

        Assert.Equal(["invoice-south", "north-shop"], await SearchAsync(app, scope));
    }

    [Fact]
    public async Task Without_a_right_in_any_shop_the_answer_is_403()
    {
        await using var app = await StartAsync(Shops.With());
        using var client = app.CreateClient(TestTenants.Acme);

        using var response = await client.GetAsync(Path("units"), Token);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Records_carry_the_names_of_users_and_units_the_app_knows()
    {
        await using var app = await StartAsync(Shops.With((AuditApp.ReadChanges, [])));
        var scope = Guid.CreateVersion7(app.Time.GetUtcNow());
        await StoreAsync(app, Records.Note(app.Time, scopeId: scope) with
        {
            UnitId = Shops.NorthShop.Value,
            ActingForUserId = "user-7",
        });
        await StoreAsync(app, Records.Note(app.Time, userId: null, scopeId: scope) with
        {
            UnitId = Guid.CreateVersion7(app.Time.GetUtcNow()),
            SystemActor = "system:job:notes.copy",
            TriggeredByUserId = "user-gone",
        });

        var records = (await SearchPageAsync(app, scope)).Items;

        Assert.Equal(
            [(null, null, null, null), ("Jos Peeters", "Mia Jansen", null, "North / Shop 1")],
            records.Select(r => (r.UserName, r.ActingForUserName, r.TriggeredByUserName, r.UnitName)));
    }

    [Fact]
    public async Task The_choices_of_the_unit_filter_are_the_units_of_the_caller()
    {
        await using var app = await StartAsync(
            Shops.With((AuditApp.ReadChanges, [Shops.North]), (InvoiceChanges, [Shops.SouthShop])));

        Assert.Equal(
            ["North", "North / Shop 1", "North / Shop 2", "South / Shop 1"],
            await OptionsAsync(app, "units"));
        Assert.Equal(["North / Shop 1", "South / Shop 1"], await OptionsAsync(app, "units?search=shop%201"));
        Assert.Equal(["South / Shop 1"], await OptionsAsync(app, $"units?search={Shops.SouthShop.Value}"));
        Assert.Empty(await OptionsAsync(app, $"units?search={Shops.South.Value}"));
    }

    [Fact]
    public async Task Users_are_found_by_name_only_with_a_right_for_the_whole_tenant()
    {
        await using var everywhere = await StartAsync(Shops.With((AuditApp.ReadChanges, [])));
        await using var oneShop = await StartAsync(Shops.With((AuditApp.ReadChanges, [Shops.NorthShop])));

        Assert.Equal(["Mia Jansen"], await OptionsAsync(everywhere, "users?search=mia"));
        Assert.Equal(["Jos Peeters"], await OptionsAsync(everywhere, "users?search=user-42"));
        Assert.Empty(await OptionsAsync(oneShop, "users?search=mia"));
    }

    [Fact]
    public async Task The_access_tells_which_modules_and_filters_there_are()
    {
        await using var oneShop = await StartAsync(Shops.With((AuditApp.ReadChanges, [Shops.NorthShop])));
        await using var none = await StartAsync(Shops.With());
        await using var withoutUnits = await StartAsync(_ => { });

        Assert.Equal(("notes", true, false), await AccessAsync(oneShop));
        Assert.Equal(("", false, false), await AccessAsync(none));
        Assert.Equal(("notes", false, false), await AccessAsync(withoutUnits, AuditApp.ReadChanges));
    }

    private Task<AuditApp> StartAsync(Action<IServiceCollection> configureServices) =>
        AuditApp.StartAsync(database.ConnectionString, configureServices: configureServices);

    private static Uri Path(string path) => new($"/api/moderato/audit/{path}", UriKind.Relative);

    private static async Task<Guid> StoreOnePerUnitAsync(AuditApp app)
    {
        var scope = Guid.CreateVersion7(app.Time.GetUtcNow());
        await StoreAsync(app, scope, "no-unit", null);
        await StoreAsync(app, scope, "north", Shops.North);
        await StoreAsync(app, scope, "north-shop", Shops.NorthShop);
        await StoreAsync(app, scope, "south-shop", Shops.SouthShop);
        return scope;
    }

    private static Task StoreAsync(AuditApp app, Guid scope, string entityId, UnitId? unit, string module = "notes") =>
        StoreAsync(
            app,
            Records.Note(app.Time, entityId: entityId, scopeId: scope, module: module) with { UnitId = unit?.Value });

    private static async Task StoreAsync(AuditApp app, AuditRecordedIntegrationEvent record)
    {
        var delivered = await app.DeliverAsync(record, record.TenantId?.ToString(), publisher: record.Module);
        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
    }

    private static async Task<IEnumerable<string?>> SearchAsync(AuditApp app, Guid scope) =>
        (await SearchPageAsync(app, scope)).Items.Select(r => r.EntityId).Order(StringComparer.Ordinal);

    private static async Task<PagedResult<AuditRecordItem>> SearchPageAsync(AuditApp app, Guid scope)
    {
        using var client = app.CreateClient(TestTenants.Acme);
        using var response = await client.QueryAsJsonAsync(
            Path("records"),
            new AuditRecordsQuery { ScopeId = scope },
            Token);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.ReadPageAsync<AuditRecordItem>(Token);
    }

    private static async Task<IEnumerable<string?>> GetTreeAsync(AuditApp app, Guid scope)
    {
        using var client = app.CreateClient(TestTenants.Acme);
        var tree = await client.GetFromJsonAsync<AuditScopeTree>(Path($"scopes/{scope}/tree"), Token);
        return tree!.Records.Select(r => r.EntityId).Order(StringComparer.Ordinal);
    }

    private static async Task<IEnumerable<string>> OptionsAsync(AuditApp app, string path)
    {
        using var client = app.CreateClient(TestTenants.Acme);
        return (await client.GetFromJsonAsync<AuditFilterOptions>(Path(path), Token))!.Items.Select(unit => unit.Name);
    }

    private static async Task<(string Modules, bool HasUnits, bool HasUserNames)> AccessAsync(
        AuditApp app,
        params string[] permissions)
    {
        using var client = app.CreateClient(TestTenants.Acme, "auditor-1", permissions);
        var access = (await client.GetFromJsonAsync<AuditAccess>(Path("access"), Token))!;
        return (string.Join(',', access.Modules), access.HasUnits, access.HasUserNames);
    }
}
