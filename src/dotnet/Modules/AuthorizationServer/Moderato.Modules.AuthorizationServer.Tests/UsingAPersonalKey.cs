using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Mcp;
using Moderato.Auditing.Abstractions;
using Moderato.Modularity;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.MultiTenancy.Primitives;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.AspNetCore;
using Moderato.Units.Primitives;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class UsingAPersonalKey(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    private readonly RecordedEvents _events = new();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_key_calls_as_its_user_with_the_key_as_application()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "ann");

        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        var me = await WhoAmIAsync(app, created.Secret);
        Assert.Equal(user.ToString(), me.UserId);
        Assert.Equal($"personal-key:{created.Key.Id:N}", me.Application);
        Assert.Equal(created.Key.ClientId, me.Application);
        Assert.Equal("api", me.Channel);
        Assert.Equal(TestTenants.Acme, me.TenantId);
        Assert.Equal([IdentityApp.ReadAccounts], me.Permissions);
    }

    [Fact]
    public async Task The_secret_is_shown_once_and_has_a_prefix_for_secret_scanners()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "bob");

        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        Assert.StartsWith("mod_pk_", created.Secret, StringComparison.Ordinal);
        var listed = Assert.Single(await keys.ListAsync(user, Cancel));
        Assert.StartsWith(listed.Prefix, created.Secret, StringComparison.Ordinal);
        Assert.DoesNotContain(created.Secret, listed.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_key_cannot_take_a_decision_step()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "cy");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        Assert.Equal(HttpStatusCode.Forbidden, await PostAsync(app, created.Secret));
    }

    [Fact]
    public async Task A_key_for_a_group_the_app_does_not_allow_is_refused()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "di");

        var refused = await Assert.ThrowsAnyAsync<ArgumentException>(
            () => keys.CreateAsync(user, "test", NewKey(app) with { PermissionGroups = [ConnectApp.Open] }, Cancel));

        Assert.Contains(ConnectApp.Open, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_key_never_does_more_than_its_user()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "ed", "nobody");

        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        Assert.Empty((await WhoAmIAsync(app, created.Secret)).Permissions);
    }

    [Fact]
    public async Task A_revoked_key_gets_401()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "flo");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(app, created.Secret));

        Assert.True(await keys.RevokeAsync(user, created.Key.Id, Cancel));

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, created.Secret));
        Assert.False(await keys.RevokeAsync(user, created.Key.Id, Cancel));
    }

    [Fact]
    public async Task An_expired_key_gets_401()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "gus");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        app.App.Time.Advance(TimeSpan.FromDays(31));

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, created.Secret));
    }

    [Fact]
    public async Task A_blocked_user_s_key_gets_401()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "hal");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        await app.SetEnabledAsync(user.ToString(), isEnabled: false);

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, created.Secret));
    }

    [Fact]
    public async Task A_wrong_secret_gets_401()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "ivo");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, created.Secret[..^1] + "x"));
    }

    [Fact]
    public async Task A_duplicate_has_a_new_secret_and_the_old_key_keeps_working()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "jan");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        var again = await keys.DuplicateAsync(user, created.Key.Id, app.App.Time.GetUtcNow().AddDays(60), Cancel);

        Assert.NotNull(again);
        Assert.NotEqual(created.Key.Id, again.Key.Id);
        Assert.NotEqual(created.Secret, again.Secret);
        Assert.Equal(created.Key.Name, again.Key.Name);
        Assert.Equal(created.Key.PermissionGroups, again.Key.PermissionGroups);
        Assert.Equal(created.Key.Tenants, again.Key.Tenants);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(app, created.Secret));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(app, again.Secret));
        Assert.Equal(
            [(SecurityEventKeys.KeyCreated, created.Key.ClientId), (SecurityEventKeys.KeyCreated, again.Key.ClientId)],
            _events.Recorded.Select(e => (e.Key, (string)e.Parameters!["application"].Value!)));
        Assert.True(await keys.RevokeAsync(user, created.Key.Id, Cancel));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(app, again.Secret));
    }

    [Fact]
    public async Task Only_the_owner_can_revoke_or_duplicate()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "kim");
        var (other, _) = await UserAsync(app, "leo");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        Assert.False(await keys.RevokeAsync(other, created.Key.Id, Cancel));
        Assert.Null(await keys.DuplicateAsync(other, created.Key.Id, app.App.Time.GetUtcNow().AddDays(1), Cancel));
        Assert.Empty(await keys.ListAsync(other, Cancel));
    }

    [Fact]
    public async Task A_tenant_that_allows_fewer_groups_counts_for_existing_keys()
    {
        await using var app = await StartAsync(canOpen: true);
        var (user, keys) = await UserAsync(app, "pia");
        var both = NewKey(app) with { PermissionGroups = [ConnectApp.Read, ConnectApp.Open] };
        var created = await keys.CreateAsync(user, "test", both, Cancel);
        var permissions = (await WhoAmIAsync(app, created.Secret)).Permissions;
        Assert.Equal([IdentityApp.OpenAccounts, IdentityApp.ReadAccounts], permissions.Order());

        var onlyRead = new PersonalKeyTenantLimits { Groups = { ConnectApp.Read } };
        LimitsOf(app).TenantPersonalKeys[TestTenants.Acme] = onlyRead;

        Assert.Equal([IdentityApp.ReadAccounts], (await WhoAmIAsync(app, created.Secret)).Permissions);
    }

    [Fact]
    public async Task A_tenant_can_switch_keys_off_for_existing_and_new_keys()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "ron");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        LimitsOf(app).TenantPersonalKeys[TestTenants.Acme] = new PersonalKeyTenantLimits { IsAllowed = false };

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, created.Secret));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => keys.CreateAsync(user, "test", NewKey(app), Cancel));
    }

    [Fact]
    public async Task A_tenant_never_widens_what_the_app_allows()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "sue");
        LimitsOf(app).TenantPersonalKeys[TestTenants.Acme] = new PersonalKeyTenantLimits
        {
            Groups = { ConnectApp.Read, ConnectApp.Open },
            MaximumLifetime = TimeSpan.FromDays(3650),
        };

        var tooMuch = NewKey(app) with { PermissionGroups = [ConnectApp.Open] };
        var tooLong = NewKey(app) with { ExpiresAt = app.App.Time.GetUtcNow().AddDays(400) };

        await Assert.ThrowsAnyAsync<ArgumentException>(() => keys.CreateAsync(user, "test", tooMuch, Cancel));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => keys.CreateAsync(user, "test", tooLong, Cancel));
    }

    [Fact]
    public async Task A_shorter_maximum_lifetime_counts_for_existing_keys()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "tom");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);
        LimitsOf(app).PersonalKeyMaximumLifetime = TimeSpan.FromDays(7);
        app.App.Time.Advance(TimeSpan.FromDays(6));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(app, created.Secret));

        app.App.Time.Advance(TimeSpan.FromDays(2));

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, created.Secret));
    }

    [Fact]
    public async Task A_tenant_can_shorten_the_lifetime_of_existing_keys()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "uli");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);
        LimitsOf(app).TenantPersonalKeys[TestTenants.Acme] =
            new PersonalKeyTenantLimits { MaximumLifetime = TimeSpan.FromDays(5) };

        app.App.Time.Advance(TimeSpan.FromDays(6));

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, created.Secret));
    }

    [Fact]
    public async Task An_admin_lists_filters_and_revokes_keys_within_the_scope()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "vic");
        var globex = new[] { TenantId.Parse(TestTenants.Globex, null) };
        var one = await keys.CreateAsync(user, "test", NewKey(app) with { Name = "one" }, Cancel);
        var two = await keys.CreateAsync(user, "test", NewKey(app) with { Name = "two", Tenants = globex }, Cancel);
        var three = await keys.CreateAsync(user, "test", NewKey(app) with { Name = "three" }, Cancel);
        var everyone = PersonalKeyScope.Platform;
        var mine = new PersonalKeyFilter { User = user };
        var acme = PersonalKeyScope.OfTenant(TenantId.Parse(TestTenants.Acme, null));

        Assert.Equal(3, (await keys.FindAsync(everyone, mine, Cancel)).Count);
        Assert.Equal(["one", "three"], await NamesAsync(keys, acme, mine));
        Assert.Equal(["two"], await NamesAsync(keys, everyone, mine with { Tenant = globex[0] }));
        Assert.Empty(await NamesAsync(keys, everyone, mine with { PermissionGroup = ConnectApp.Open }));

        Assert.Equal(2, await keys.CountAsync(acme, mine, Cancel));
        Assert.Equal(1, await keys.RevokeSelectedAsync(acme, [one.Key.Id, two.Key.Id], Cancel));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, one.Secret));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(app, two.Secret));
        Assert.Equal(1, await keys.RevokeMatchingAsync(acme, mine, Cancel));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, three.Secret));
        Assert.Equal(1, await keys.RevokeMatchingAsync(everyone, mine, Cancel));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, two.Secret));
    }

    [Fact]
    public async Task The_list_filters_on_the_end_date_and_on_last_use()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "wim");
        var now = app.App.Time.GetUtcNow();
        var used = await keys.CreateAsync(user, "test", NewKey(app) with { Name = "used" }, Cancel);
        var soon = NewKey(app) with { Name = "idle", ExpiresAt = now.AddDays(5) };
        var idle = await keys.CreateAsync(user, "test", soon, Cancel);
        await StatusAsync(app, used.Secret);
        var everyone = PersonalKeyScope.Platform;
        var mine = new PersonalKeyFilter { User = user };

        var listed = await keys.FindAsync(everyone, mine, Cancel);
        Assert.Equal(now, listed.Single(key => key.Name == "used").LastUsedAt);
        Assert.Null(listed.Single(key => key.Name == "idle").LastUsedAt);
        Assert.Equal(["idle"], await NamesAsync(keys, everyone, mine with { NotUsedSince = now }));
        Assert.Equal(["idle"], await NamesAsync(keys, everyone, mine with { ExpiresBefore = now.AddDays(10) }));
        Assert.Equal(["used"], await NamesAsync(keys, everyone, mine with { ExpiresAfter = now.AddDays(10) }));
        var ownIdle = await keys.FindAsync(PersonalKeyScope.OfUser(user), mine with { NotUsedSince = now }, Cancel);
        Assert.Equal(idle.Key.Id, ownIdle.Single().Id);
    }

    [Fact]
    public async Task A_key_works_on_an_mcp_endpoint_with_the_tools_of_its_groups_and_a_revoked_key_gets_401()
    {
        await using var app = await StartAsync(
            arrange: builder =>
            {
                builder.AddModule<ConnectingAnAiClient.AccountsModule>();
                builder.AddModeratoMcp(mcp => mcp.WithoutAudit("accounts"));
            },
            map: routes => routes.MapModeratoMcp("/mcp", mcp => mcp.AddModules()),
            canOpen: true);
        var (user, keys) = await UserAsync(app, "xan");
        var readOnly = await keys.CreateAsync(user, "test", NewKey(app), Cancel);
        var both = await keys.CreateAsync(
            user,
            "test",
            NewKey(app) with { PermissionGroups = [ConnectApp.Read, ConnectApp.Open] },
            Cancel);

        Assert.Equal(["find_accounts"], await ToolsAsync(app, readOnly.Secret));
        Assert.Equal(["find_accounts", "open_account"], await ToolsAsync(app, both.Secret));
        Assert.True(await keys.RevokeAsync(user, readOnly.Key.Id, Cancel));
        using var http = McpClientFor(app, readOnly.Secret);
        using var body = JsonContent.Create(new { });
        using var refused = await http.PostAsync(new Uri("/mcp", UriKind.Relative), body, Cancel);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(366)]
    public async Task A_key_needs_an_expiry_in_the_future_within_the_maximum(int days)
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "mia");
        var key = NewKey(app) with { ExpiresAt = app.App.Time.GetUtcNow().AddDays(days) };

        await Assert.ThrowsAnyAsync<ArgumentException>(() => keys.CreateAsync(user, "test", key, Cancel));
    }

    [Fact]
    public async Task A_key_works_in_its_tenant_only()
    {
        await using var app = await StartAsync(UseTenantPath);
        var (user, keys) = await UserAsync(app, "ned", isInPath: true);
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(app, created.Secret, $"/t/acme{ConnectApp.Me}"));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, created.Secret, $"/t/globex{ConnectApp.Me}"));
    }

    [Fact]
    public async Task A_key_of_several_tenants_works_in_each_of_them()
    {
        await using var app = await StartAsync(UseTenantPath);
        var (user, keys) = await UserAsync(app, "oda", isInPath: true);
        var both = NewKey(app) with
        {
            Tenants = [TenantId.Parse(TestTenants.Acme, null), TenantId.Parse(TestTenants.Globex, null)],
        };
        var created = await keys.CreateAsync(user, "test", both, Cancel);

        var inAcme = await WhoAmIAsync(app, created.Secret, $"/t/acme{ConnectApp.Me}");
        var inGlobex = await WhoAmIAsync(app, created.Secret, $"/t/globex{ConnectApp.Me}");
        Assert.Equal((TestTenants.Acme, TestTenants.Globex), (inAcme.TenantId, inGlobex.TenantId));
    }

    [Fact]
    public async Task Creating_and_revoking_are_security_events_of_the_user()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "pam");

        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);
        await keys.RevokeAsync(user, created.Key.Id, Cancel);

        Assert.Equal(
            [
                (SecurityEventKeys.KeyCreated, user.ToString(), created.Key.ClientId),
                (SecurityEventKeys.KeyRevoked, user.ToString(), created.Key.ClientId),
            ],
            _events.Recorded.Select(e => (e.Key, e.AccountUserId, e.Parameters!["application"].Value)));
    }

    private static readonly UnitId Core = UnitId.From(Guid.Parse("0193a000-0000-7000-8000-000000000001"));
    private static readonly UnitId Labs = UnitId.From(Guid.Parse("0193a000-0000-7000-8000-000000000002"));
    private static readonly UnitId Studio = UnitId.From(Guid.Parse("0193a000-0000-7000-8000-000000000003"));

    [Theory]
    [InlineData("/w/core/where")]
    [InlineData("/w/core/p/studio/where")]
    public async Task A_key_for_a_unit_works_in_it_and_below(string address)
    {
        await using var app = await StartWithUnitsAsync();
        var (user, keys) = await UserAsync(app, "una");
        var created = await keys.CreateAsync(user, "test", NewKey(app) with { Units = [Core] }, Cancel);

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(app, created.Secret, address));
    }

    [Theory]
    [InlineData("/w/labs/where")]
    [InlineData("/where")]
    public async Task A_key_for_a_unit_is_refused_in_another_unit_and_without_a_unit(string address)
    {
        await using var app = await StartWithUnitsAsync();
        var (user, keys) = await UserAsync(app, "unb");
        var created = await keys.CreateAsync(user, "test", NewKey(app) with { Units = [Core] }, Cancel);

        using var response = await CallAsync(app, created.Secret, address);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(
            "units.credential-not-allowed", await response.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_key_without_units_works_in_every_unit()
    {
        await using var app = await StartWithUnitsAsync();
        var (user, keys) = await UserAsync(app, "unc");
        var open = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(app, open.Secret, "/w/labs/where"));
    }

    [Fact]
    public async Task An_app_without_units_refuses_a_key_for_units()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "und");

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => keys.CreateAsync(user, "test", NewKey(app) with { Units = [Core] }, Cancel));
    }

    [Fact]
    public async Task An_app_without_units_does_not_accept_a_key_that_has_units()
    {
        await using var app = await StartAsync(map: routes => routes.MapGet("/api/units", () => "ok")
            .RequireAccessToken());
        var (user, keys) = await UserAsync(app, "une");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);
        await using (var scope = app.App.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<AuthorizationServerDbContext>();
            await database.PersonalKeys.ExecuteUpdateAsync(
                set => set.SetProperty(row => row.Units, Core.Value.ToString("D")),
                Cancel);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, created.Secret, "/api/units"));
    }

    private Task<ConnectApp> StartWithUnitsAsync() => StartAsync(
        arrange: builder =>
        {
            builder.AddModeratoUnits(units => units.UsePath<Project>("/w/{workspace}/p/{project}"));
            builder.Services.AddSingleton<IUnitTree>(new Board());
        },
        map: routes => routes.MapGet("/where", () => "here").RequireAccessToken());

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

    private sealed class Board : IUnitTree
    {
        private static readonly UnitTree Tree = new(
        [
            new UnitNode(typeof(Workspace), Core, null) { Slug = UnitSlug.From("core"), Name = "Core" },
            new UnitNode(typeof(Workspace), Labs, null) { Slug = UnitSlug.From("labs"), Name = "Labs" },
            new UnitNode(typeof(Project), Studio, Core) { Slug = UnitSlug.From("studio"), Name = "Studio" },
        ]);

        public ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken) => ValueTask.FromResult(Tree);

        public UnitTree GetNow() => Tree;

        public void Evict()
        {
        }
    }

    [Fact]
    public async Task A_duplicate_and_the_admin_filter_keep_the_units()
    {
        await using var app = await StartWithUnitsAsync();
        var (user, keys) = await UserAsync(app, "ugo");
        var one = await keys.CreateAsync(user, "test", NewKey(app) with { Name = "one", Units = [Core] }, Cancel);
        await keys.CreateAsync(user, "test", NewKey(app) with { Name = "two", Units = [Labs] }, Cancel);
        await keys.CreateAsync(user, "test", NewKey(app) with { Name = "three" }, Cancel);

        var copy = await keys.DuplicateAsync(user, one.Key.Id, one.Key.ExpiresAt, Cancel);

        Assert.Equal([Core], copy!.Key.Units);
        Assert.Equal(
            ["one", "one"],
            await NamesAsync(keys, PersonalKeyScope.Platform, new PersonalKeyFilter { User = user, Unit = Core }));
    }

    [Fact]
    public async Task A_key_cannot_be_limited_to_the_default_unit_id()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "uli");

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => keys.CreateAsync(user, "test", NewKey(app) with { Units = [default] }, Cancel));
    }

    private static async Task<string[]> NamesAsync(
        IPersonalKeys keys,
        PersonalKeyScope scope,
        PersonalKeyFilter filter) =>
        [.. (await keys.FindAsync(scope, filter, Cancel)).Select(key => key.Name).Order()];

    private static AuthorizationServerOptions LimitsOf(ConnectApp app) =>
        app.App.Services.GetRequiredService<IOptionsMonitor<AuthorizationServerOptions>>().CurrentValue;

    private static HttpClient McpClientFor(ConnectApp app, string secret)
    {
        var client = ((TestServer)app.App.Services.GetRequiredService<IServer>()).CreateClient();
        client.BaseAddress = new Uri("https://app.test");
        client.DefaultRequestHeaders.Authorization = new("Bearer", secret);
        return client;
    }

    private static async Task<string[]> ToolsAsync(ConnectApp app, string secret)
    {
        using var http = McpClientFor(app, secret);
        await using var client = await ModelContextProtocol.Client.McpClient.CreateAsync(
            new HttpClientTransport(
                new HttpClientTransportOptions
                {
                    Endpoint = new Uri("https://app.test/mcp"),
                    TransportMode = HttpTransportMode.StreamableHttp,
                },
                http),
            cancellationToken: Cancel);
        return [.. (await client.ListToolsAsync(cancellationToken: Cancel)).Select(tool => tool.Name).Order()];
    }

    private static NewPersonalKey NewKey(ConnectApp app) => new(
        "Factory",
        app.App.Time.GetUtcNow().AddDays(30),
        [ConnectApp.Read])
    {
        Tenants = [TenantId.Parse(TestTenants.Acme, null)],
    };

    private static void UseTenantPath(TenantResolutionBuilder tenants) =>
        tenants.UsePath("/t/{tenant}");

    private static async Task<(AppUserId User, IPersonalKeys Keys)> UserAsync(
        ConnectApp app,
        string name,
        string role = "teller",
        bool isInPath = false)
    {
        MeResponse me;
        if (isInPath)
        {
            using var browser = await app.SignInAsync(name);
            using var response = await browser.NavigateAsync($"/t/acme{ConnectApp.AuthorizeUrl()}");
            me = await app.WhoAmIAsync(
                await app.TradeAsync(ConnectApp.AnswerIn(response)["code"]),
                $"/t/acme{ConnectApp.Me}");
        }
        else
        {
            await app.GiveRolesAsync(name, role);
            me = await app.WhoAmIAsync(await app.ConnectAsync(name));
        }

        var scope = app.App.Services.CreateAsyncScope();
        return (AppUserId.Parse(me.UserId!, null), scope.ServiceProvider.GetRequiredService<IPersonalKeys>());
    }

    private static async Task<HttpResponseMessage> CallAsync(
        ConnectApp app,
        string secret,
        string path = ConnectApp.Me,
        HttpMethod? method = null)
    {
        using var request = new HttpRequestMessage(method ?? HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        return await app.Client.SendAsync(request, Cancel);
    }

    private static async Task<HttpStatusCode> StatusAsync(
        ConnectApp app,
        string secret,
        string path = ConnectApp.Me)
    {
        using var response = await CallAsync(app, secret, path);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> PostAsync(ConnectApp app, string secret)
    {
        using var response = await CallAsync(app, secret, ConnectApp.Accounts, HttpMethod.Post);
        return response.StatusCode;
    }

    private static async Task<MeResponse> WhoAmIAsync(ConnectApp app, string secret, string path = ConnectApp.Me)
    {
        using var response = await CallAsync(app, secret, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MeResponse>(Cancel))!;
    }

    private Task<ConnectApp> StartAsync(
        Action<TenantResolutionBuilder>? tenants = null,
        Action<IHostApplicationBuilder>? arrange = null,
        Action<IEndpointRouteBuilder>? map = null,
        bool canOpen = false) =>
        ConnectApp.StartAsync(
            database,
            server: module =>
                module.AllowPersonalKeys(canOpen ? [ConnectApp.Read, ConnectApp.Open] : [ConnectApp.Read]),
            tenants: tenants,
            services: collection => collection.AddSingleton<ISecurityEventRecorder>(_events),
            arrange: arrange,
            map: map);

    private sealed class RecordedEvents : ISecurityEventRecorder
    {
        private readonly ConcurrentQueue<SecurityEvent> _recorded = new();

        public IEnumerable<SecurityEvent> Recorded => _recorded.Where(
            recorded => recorded.Key is SecurityEventKeys.KeyCreated or SecurityEventKeys.KeyRevoked);

        public Task RecordAsync(SecurityEvent securityEvent, CancellationToken cancellationToken)
        {
            _recorded.Enqueue(securityEvent);
            return Task.CompletedTask;
        }
    }
}
