using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.AspNetCore;
using Moderato.Units.Primitives;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MakingAPersonalKeyOnTheAccountPage(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    private const string Keys = "/api/moderato/authorization-server/account/personal-keys";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_form_offers_the_groups_the_app_allows_and_no_units_without_units()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("mila");

        using var response = await browser.FetchAsync($"{Keys}/options");
        var options = await response.JsonAsync();

        Assert.Equal([ConnectApp.Read], options.GetProperty("permissionGroups").EnumerateArray().Select(Text));
        Assert.True(options.GetProperty("maximumLifetimeDays").GetInt32() > 0);
        Assert.Empty(options.GetProperty("units").EnumerateArray());
    }

    [Fact]
    public async Task The_form_offers_only_units_the_user_may_see_and_none_below_an_archived_parent()
    {
        await using var app = await StartWithUnitsAsync();
        using var browser = await app.SignInAsync("pia");

        using var response = await browser.FetchAsync($"{Keys}/options");
        var options = await response.JsonAsync();

        Assert.Equal(
            ["Core", "Studio"],
            options.GetProperty("units").EnumerateArray().Select(unit => unit.GetProperty("name").GetString()).Order());
    }

    [Fact]
    public async Task The_form_offers_the_units_of_the_tenant_of_the_session_only()
    {
        await using var app = await StartWithUnitsAsync();
        using var browser = await app.SignInAsync("tess", TestTenants.Globex);

        using var response = await browser.FetchAsync($"{Keys}/options");
        var options = await response.JsonAsync();

        Assert.Equal(
            ["Harbour"],
            options.GetProperty("units").EnumerateArray().Select(unit => unit.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task The_own_list_names_the_units_of_a_key_and_never_a_unit_of_another_tenant()
    {
        await using var app = await StartWithUnitsAsync();
        using var browser = await app.SignInAsync("uma");
        await StoreKeyAsync(app, "uma", Core, Harbour);

        using var listed = await browser.FetchAsync(Keys);
        var key = Assert.Single((await listed.JsonAsync()).GetProperty("items").EnumerateArray());

        Assert.Equal(
            ["Core", Harbour.Value.ToString("D")],
            key.GetProperty("unitNames").EnumerateArray().Select(Text));
    }

    [Fact]
    public async Task A_key_is_limited_to_units_the_form_offers()
    {
        await using var app = await StartWithUnitsAsync();
        using var browser = await app.SignInAsync("vera");

        using var made = await browser.SendJsonAsync(HttpMethod.Post, Keys, NewKey("Factory", app, Core, Studio));

        Assert.Equal(HttpStatusCode.OK, made.StatusCode);
    }

    [Fact]
    public async Task A_unit_the_form_does_not_offer_is_refused_with_the_same_answer_as_an_unknown_unit()
    {
        await using var app = await StartWithUnitsAsync();
        using var browser = await app.SignInAsync("wim");
        var unknown = await RefusalAsync(UnitId.From(Guid.CreateVersion7()));

        Assert.Equal("""["A key can only be limited to units of this organization that you may see."]""", unknown);
        Assert.Equal(unknown, await RefusalAsync(Harbour));
        Assert.Equal(unknown, await RefusalAsync(Labs));
        Assert.Equal(unknown, await RefusalAsync(Legacy));
        Assert.Equal(unknown, await RefusalAsync(Core, Harbour));
        using var listed = await browser.FetchAsync(Keys);
        Assert.Empty((await listed.JsonAsync()).GetProperty("items").EnumerateArray());

        async Task<string> RefusalAsync(params UnitId[] units)
        {
            using var refused = await browser.SendJsonAsync(HttpMethod.Post, Keys, NewKey("Factory", app, units));
            return await UnitErrorAsync(refused);
        }
    }

    [Fact]
    public async Task A_key_is_not_duplicated_when_the_form_would_not_offer_its_units()
    {
        await using var app = await StartWithUnitsAsync();
        using var browser = await app.SignInAsync("xena");
        var seen = await StoreKeyAsync(app, "xena", Core);
        var otherTenant = await StoreKeyAsync(app, "xena", Harbour);
        var notSeen = await StoreKeyAsync(app, "xena", Labs);
        var unknown = await StoreKeyAsync(app, "xena", UnitId.From(Guid.CreateVersion7()));

        using var copy = await DuplicateAsync(seen);
        using var ofOtherTenant = await DuplicateAsync(otherTenant);
        using var ofNotSeen = await DuplicateAsync(notSeen);
        using var ofUnknown = await DuplicateAsync(unknown);

        Assert.Equal(HttpStatusCode.OK, copy.StatusCode);
        var refusal = await UnitErrorAsync(ofUnknown);
        Assert.Equal(refusal, await UnitErrorAsync(ofOtherTenant));
        Assert.Equal(refusal, await UnitErrorAsync(ofNotSeen));

        Task<HttpResponseMessage> DuplicateAsync(Guid id) => browser.SendJsonAsync(
            HttpMethod.Post,
            $"{Keys}/{id}/duplicate",
            new { expiresAt = app.App.Time.GetUtcNow().AddDays(2) });
    }

    [Fact]
    public async Task A_user_makes_a_key_that_is_listed_and_shows_its_secret_once()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("noor");

        using var created = await browser.SendJsonAsync(HttpMethod.Post, Keys, NewKey("Factory", app));
        var key = await created.JsonAsync();

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.StartsWith("mod_pk_", key.GetProperty("secret").GetString(), StringComparison.Ordinal);
        using var listed = await browser.FetchAsync(Keys);
        var body = await listed.Content.ReadAsStringAsync(Cancel);
        Assert.Contains("Factory", body, StringComparison.Ordinal);
        Assert.DoesNotContain(key.GetProperty("secret").GetString()!, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_key_with_a_group_that_is_not_allowed_is_refused_with_a_validation_problem()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("odin");

        using var refused = await browser.SendJsonAsync(
            HttpMethod.Post,
            Keys,
            new { name = "Bad", expiresAt = app.App.Time.GetUtcNow().AddDays(1), permissionGroups = BadGroups });

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var error = await refused.Content.ReadAsStringAsync(Cancel);
        Assert.Contains("A personal key cannot have the permission group", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Parameter", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_key_limited_to_units_is_refused_when_the_app_has_no_units()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("pia");

        using var refused = await browser.SendJsonAsync(
            HttpMethod.Post,
            Keys,
            new
            {
                name = "Units",
                expiresAt = app.App.Time.GetUtcNow().AddDays(1),
                permissionGroups = new[] { ConnectApp.Read },
                unitIds = new[] { Guid.CreateVersion7() },
            });

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [Fact]
    public async Task A_duplicate_is_a_new_key_with_a_new_secret_and_the_old_one_keeps_working()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("quin");
        using var first = await browser.SendJsonAsync(HttpMethod.Post, Keys, NewKey("Factory", app));
        var original = await first.JsonAsync();

        using var copy = await browser.SendJsonAsync(
            HttpMethod.Post,
            $"{Keys}/{original.GetProperty("personalKeyId").GetGuid()}/duplicate",
            new { expiresAt = app.App.Time.GetUtcNow().AddDays(2) });
        var duplicate = await copy.JsonAsync();

        Assert.Equal(HttpStatusCode.OK, copy.StatusCode);
        Assert.NotEqual(original.GetProperty("secret").GetString(), duplicate.GetProperty("secret").GetString());
        Assert.Equal("Factory", duplicate.GetProperty("name").GetString());
        using var listed = await browser.FetchAsync(Keys);
        Assert.Equal(2, (await listed.JsonAsync()).GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Nobody_duplicates_the_key_of_another_user()
    {
        await using var app = await StartAsync();
        using var owner = await app.SignInAsync("rae");
        using var other = await app.SignInAsync("sam");
        using var made = await owner.SendJsonAsync(HttpMethod.Post, Keys, NewKey("Private", app));
        var id = (await made.JsonAsync()).GetProperty("personalKeyId").GetGuid();

        using var copy = await other.SendJsonAsync(
            HttpMethod.Post,
            $"{Keys}/{id}/duplicate",
            new { expiresAt = app.App.Time.GetUtcNow().AddDays(2) });

        Assert.Equal(HttpStatusCode.NotFound, copy.StatusCode);
    }

    private static object NewKey(string name, ConnectApp app, params UnitId[] units) => new
    {
        name,
        expiresAt = app.App.Time.GetUtcNow().AddDays(1),
        permissionGroups = new[] { ConnectApp.Read },
        unitIds = units.Select(unit => unit.Value).ToArray(),
    };

    private static async Task<string> UnitErrorAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = Assert.Single((await response.JsonAsync()).GetProperty("errors").EnumerateObject());
        Assert.Equal("unitIds", error.Name, ignoreCase: true);
        return error.Value.GetRawText();
    }

    // Past the check of the endpoint, as a key made before a unit was moved or a role was taken away.
    private static async Task<Guid> StoreKeyAsync(ConnectApp app, string user, params UnitId[] units)
    {
        var id = AppUserId.Parse((await app.WhoAmIAsync(await app.ConnectAsync(user))).UserId!, null);
        await using var scope = app.App.Services.CreateAsyncScope();
        var created = await scope.ServiceProvider.GetRequiredService<IPersonalKeys>().CreateAsync(
            id,
            "oidc",
            new NewPersonalKey("Factory", app.App.Time.GetUtcNow().AddDays(1), [ConnectApp.Read])
            {
                Tenants = [TenantId.Parse(TestTenants.Acme, null)],
                Units = units,
            },
            Cancel);
        return created.Key.Id;
    }

    private static string? Text(JsonElement element) => element.GetString();

    private Task<ConnectApp> StartAsync() =>
        ConnectApp.StartAsync(
            database,
            server: module => module.AllowPersonalKeys(ConnectApp.Read),
            isMultiTenant: true);

    private Task<ConnectApp> StartWithUnitsAsync() =>
        ConnectApp.StartAsync(
            database,
            server: module => module.AllowPersonalKeys(ConnectApp.Read),
            isMultiTenant: true,
            arrange: builder =>
            {
                builder.AddModeratoUnits(units => units
                    .UsePath<Project>("/w/{workspace}/p/{project}")
                    .ListWith<Workspace>(Permission)
                    .ListWith<Project>(Permission));
                builder.Services.AddScoped<IUnitTree, Board>();
                builder.Services.AddScoped<IUnitAccess, SeenAccess>();
            });

    private const string Permission = "units.list";

    private static readonly UnitId Core = UnitId.From(Guid.Parse("0193a000-0000-7000-8000-000000000001"));
    private static readonly UnitId Labs = UnitId.From(Guid.Parse("0193a000-0000-7000-8000-000000000002"));
    private static readonly UnitId Studio = UnitId.From(Guid.Parse("0193a000-0000-7000-8000-000000000003"));
    private static readonly UnitId Old = UnitId.From(Guid.Parse("0193a000-0000-7000-8000-000000000004"));
    private static readonly UnitId Legacy = UnitId.From(Guid.Parse("0193a000-0000-7000-8000-000000000005"));
    private static readonly UnitId Harbour = UnitId.From(Guid.Parse("0193a000-0000-7000-8000-000000000006"));

    private static readonly UnitTree Tree = new(
    [
        new UnitNode(typeof(Workspace), Core, null) { Slug = UnitSlug.From("core"), Name = "Core" },
        new UnitNode(typeof(Workspace), Labs, null) { Slug = UnitSlug.From("labs"), Name = "Labs" },
        new UnitNode(typeof(Project), Studio, Core) { Slug = UnitSlug.From("studio"), Name = "Studio" },
        new UnitNode(typeof(Workspace), Old, null) { Slug = UnitSlug.From("old"), Name = "Old", IsArchived = true },
        new UnitNode(typeof(Project), Legacy, Old) { Slug = UnitSlug.From("legacy"), Name = "Legacy" },
    ]);

    private static readonly UnitTree GlobexTree = new(
    [
        new UnitNode(typeof(Workspace), Harbour, null) { Slug = UnitSlug.From("harbour"), Name = "Harbour" },
    ]);

    private static readonly string[] BadGroups = ["nope"];

    internal sealed class Workspace(
        UnitId id,
        UnitSlug slug,
        string name
    ) : Unit(id, slug, name);

    internal sealed class Project(
        UnitId id,
        UnitId parentId,
        UnitSlug slug,
        string name
    ) : Unit<Workspace>(id, parentId, slug, name);

    // The user may see Core with what is below it, Old (archived) with Legacy, and Harbour; not Labs.
    private sealed class SeenAccess(
        IUnitTree units,
        ICurrentUser user
    ) : IUnitAccess
    {
        public async ValueTask<VisibleUnits> GetAsync(string permission, CancellationToken cancellationToken) =>
            VisibleUnits.Of(
                await units.GetAsync(cancellationToken),
                user.Principal.Identity?.IsAuthenticated == true ? [Core, Old, Harbour] : []);
    }

    // As a tenant-isolated database: a tree per tenant, empty in host scope.
    private sealed class Board(
        ITenantContext tenant
    ) : IUnitTree
    {
        public ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken) => ValueTask.FromResult(GetNow());

        public UnitTree GetNow() => tenant.TenantId?.ToString() switch
        {
            TestTenants.Acme => Tree,
            TestTenants.Globex => GlobexTree,
            _ => UnitTree.Empty,
        };

        public void Evict()
        {
        }
    }
}
