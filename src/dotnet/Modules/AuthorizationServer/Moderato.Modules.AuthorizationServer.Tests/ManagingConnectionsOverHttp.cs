using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ManagingConnectionsOverHttp(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    private const string Api = "/api/moderato/authorization-server";
    private const string AdminRole = "admin";
    private const string OperatorRole = "operator";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_user_sees_and_ends_an_own_connection_in_every_tenant()
    {
        await using var app = await StartAsync();
        var inGlobex = await app.ConnectAsync("anna", TestTenants.Globex, scope: "offline_access read");
        var ofSomeoneElse = await app.ConnectAsync("bert");
        using var browser = await app.SignInAsync("anna", TestTenants.Acme);

        var listed = Assert.Single(await ItemsAsync(browser, "/account/connections"));
        Assert.Equal(ConnectApp.ClientId, listed.GetProperty("clientId").GetString());
        Assert.Equal("Globex", listed.GetProperty("tenantName").GetString());
        Assert.Equal(
            [ConnectApp.Read],
            listed.GetProperty("permissionGroups").EnumerateArray().Select(group => group.GetString()));
        await EndAsync(browser, $"/account/connections/{listed.GetProperty("connectionId").GetGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(inGlobex));
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(ofSomeoneElse));
        Assert.Empty(await ItemsAsync(browser, "/account/connections"));
    }

    [Fact]
    public async Task A_user_cannot_end_the_connection_of_someone_else()
    {
        await using var app = await StartAsync();
        var tokens = await app.ConnectAsync("cleo");
        using var owner = await app.SignInAsync("cleo");
        var id = Assert.Single(await ItemsAsync(owner, "/account/connections")).GetProperty("connectionId").GetGuid();
        using var other = await app.SignInAsync("dirk");

        await EndAsync(other, $"/account/connections/{id}");

        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(tokens));
    }

    [Fact]
    public async Task An_admin_sees_and_ends_the_connections_of_the_own_tenant_only()
    {
        await using var app = await StartAsync();
        var mine = await app.ConnectAsync("emma");
        var elsewhere = await app.ConnectAsync("finn", TestTenants.Globex);
        await app.GiveRolesAsync("admin-e", AdminRole);
        using var admin = await app.SignInAsync("admin-e");

        var tenants = (await ItemsAsync(admin, "/connections?pageSize=100"))
            .Select(item => item.GetProperty("tenantName").GetString()).Distinct();
        Assert.Equal(["Acme"], tenants);
        var emma = (await ItemsAsync(admin, "/connections?pageSize=100"))
            .Single(item => item.GetProperty("userName").GetString() == "emma");
        Assert.Contains(
            ConnectApp.ClientId,
            (await JsonAsync(admin, "/applications")).GetProperty("items").EnumerateArray()
                .Select(application => application.GetProperty("clientId").GetString()));

        using var ended = await admin.SendJsonAsync(
            HttpMethod.Post,
            $"{Api}/connections/end",
            new { clientId = ConnectApp.ClientId, userId = emma.GetProperty("userId").GetString() });

        Assert.Equal(1, (await ended.JsonAsync()).GetProperty("ended").GetInt32());
        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(mine));
        using var all = await admin.SendJsonAsync(
            HttpMethod.Post,
            $"{Api}/connections/end",
            new { clientId = ConnectApp.ClientId });
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(elsewhere));
    }

    [Theory]
    [InlineData("/connections")]
    [InlineData("/applications")]
    [InlineData("/personal-keys")]
    [InlineData("/settings/mcp-clients")]
    public async Task A_user_without_the_right_sees_no_admin_list(string path)
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("gina");

        using var response = await browser.FetchAsync(Api + path);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("/platform/connections")]
    [InlineData("/platform/personal-keys")]
    [InlineData("/platform/settings/mcp-clients")]
    public async Task An_admin_of_a_tenant_never_gets_the_lists_of_the_platform(string path)
    {
        await using var app = await StartAsync();
        await app.GiveRolesAsync("admin-h", OperatorRole);
        using var admin = await app.SignInAsync("admin-h");

        using var response = await admin.FetchAsync(Api + path);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task An_app_without_tenants_manages_everything_as_the_platform()
    {
        await using var app = await StartAsync(isMultiTenant: false);
        var tokens = await app.ConnectAsync("ines", tenant: null);
        var me = await app.WhoAmIAsync(tokens);
        await app.App.Users.SetRolesAsync(AppUserId.Parse(me.UserId!, null), [OperatorRole], Cancel);
        using var admin = await app.SignInAsync("ines", tenant: null);

        var connection = (await ItemsAsync(admin, "/platform/connections"))
            .Single(item => item.GetProperty("userName").GetString() == "ines");
        await EndAsync(admin, $"/platform/connections/{connection.GetProperty("connectionId").GetGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(tokens));
        using var ofATenant = await admin.FetchAsync($"{Api}/connections");
        Assert.Equal(HttpStatusCode.NotFound, ofATenant.StatusCode);
    }

    [Fact]
    public async Task Personal_keys_are_listed_and_revoked_by_their_user_and_by_an_admin()
    {
        await using var app = await StartAsync();
        var (first, second) = (await KeyOfAsync(app, "jana", "first"), await KeyOfAsync(app, "jana", "second"));
        using var owner = await app.SignInAsync("jana");
        await app.GiveRolesAsync("admin-j", AdminRole);
        using var admin = await app.SignInAsync("admin-j");

        var own = await ItemsAsync(owner, "/account/personal-keys");
        Assert.Equal(["first", "second"], own.Select(key => key.GetProperty("name").GetString()).Order());
        Assert.DoesNotContain(first.Secret, JsonSerializer.Serialize(own), StringComparison.Ordinal);
        await EndAsync(owner, $"/account/personal-keys/{first.Key.Id}");
        Assert.Equal(
            ["second"],
            (await ItemsAsync(admin, "/personal-keys?pageSize=100"))
                .Where(key => key.GetProperty("userName").GetString() == "jana")
                .Select(key => key.GetProperty("name").GetString()));
        await EndAsync(admin, $"/personal-keys/{second.Key.Id}");

        Assert.Empty(await ItemsAsync(owner, "/account/personal-keys"));
    }

    [Fact]
    public async Task An_admin_never_sees_the_other_tenants_of_a_personal_key()
    {
        await using var app = await StartAsync();
        await KeyOfAsync(app, "kaat", "both", TestTenants.Globex, TestTenants.Acme);
        using var owner = await app.SignInAsync("kaat");
        await app.GiveRolesAsync("admin-l", AdminRole);
        using var admin = await app.SignInAsync("admin-l");

        var seen = Assert.Single(
            await ItemsAsync(admin, "/personal-keys?pageSize=100"),
            key => key.GetProperty("name").GetString() == "both");

        Assert.Equal("kaat", seen.GetProperty("userName").GetString());
        Assert.Equal(["Acme"], TenantNamesOf(seen));
        var own = Assert.Single(await ItemsAsync(owner, "/account/personal-keys"));
        Assert.Equal(["Acme", "Globex"], TenantNamesOf(own));
    }

    [Fact]
    public async Task An_admin_changes_which_products_connect_and_an_empty_field_follows_the_platform_again()
    {
        var writer = new RecordingWriter();
        await using var app = await StartAsync(writer);
        await app.GiveRolesAsync("admin-k", AdminRole);
        using var admin = await app.SignInAsync("admin-k");

        var now = await JsonAsync(admin, "/settings/mcp-clients");
        Assert.Equal("All", now.GetProperty("policy").GetString());
        Assert.Equal("App", now.GetProperty("policyOrigin").GetProperty("setIn").GetString());
        using var saved = await admin.SendJsonAsync(
            HttpMethod.Put,
            $"{Api}/settings/mcp-clients",
            new { policy = "VerifiedOnly", verifiedClients = new[] { KnownMcpClients.Codex } });

        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        Assert.Equal(SettingLayer.Tenant, writer.Layer);
        Assert.Equal(
            [("NamedClients", true), ("Policy", false), ("VerifiedClients", false)],
            writer.Changes.Select(change => (change.Property, change.IsReset)).Order());
    }

    private Task<ConnectApp> StartAsync(ISettingsWriter? writer = null, bool isMultiTenant = true) =>
        ConnectApp.StartAsync(
            database,
            settings: new Dictionary<string, string?>
            {
                [$"Moderato:Identity:RolePermissions:{AdminRole}:0"] = AuthorizationServerPermissions.ConnectionsRead,
                [$"Moderato:Identity:RolePermissions:{AdminRole}:1"] = AuthorizationServerPermissions.ConnectionsEnd,
                [$"Moderato:Identity:RolePermissions:{AdminRole}:2"] =
                    AuthorizationServerPermissions.SettingsManageTenant,
                [$"Moderato:Identity:RolePermissions:{OperatorRole}:0"] =
                    AuthorizationServerPermissions.ConnectionsReadPlatform,
                [$"Moderato:Identity:RolePermissions:{OperatorRole}:1"] =
                    AuthorizationServerPermissions.ConnectionsEndPlatform,
                [$"Moderato:Identity:RolePermissions:{OperatorRole}:2"] =
                    AuthorizationServerPermissions.SettingsManagePlatform,
            },
            server: module => module.AllowPersonalKeys(ConnectApp.Read),
            isMultiTenant: isMultiTenant,
            services: services =>
            {
                if (writer is not null)
                    services.AddSingleton(writer);
            });

    private static async Task<CreatedPersonalKey> KeyOfAsync(
        ConnectApp app,
        string user,
        string name,
        params string[] tenants)
    {
        var id = AppUserId.Parse((await app.WhoAmIAsync(await app.ConnectAsync(user))).UserId!, null);
        await using var scope = app.App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IPersonalKeys>().CreateAsync(
            id,
            "oidc",
            new NewPersonalKey(name, app.App.Time.GetUtcNow().AddDays(1), [ConnectApp.Read])
            {
                Tenants =
                [
                    .. (tenants.Length > 0 ? tenants : [TestTenants.Acme])
                        .Select(tenant => TenantId.Parse(tenant, null)),
                ],
            },
            Cancel);
    }

    private static IEnumerable<string?> TenantNamesOf(JsonElement key) =>
        key.GetProperty("tenantNames").EnumerateArray().Select(tenant => tenant.GetString()).Order();

    private static async Task<JsonElement> JsonAsync(Browser browser, string path)
    {
        using var response = await browser.FetchAsync(Api + path);
        Assert.True(response.IsSuccessStatusCode, $"{path}: {await response.Content.ReadAsStringAsync(Cancel)}");
        return await response.JsonAsync();
    }

    private static async Task<List<JsonElement>> ItemsAsync(Browser browser, string path) =>
        [.. (await JsonAsync(browser, path)).GetProperty("items").EnumerateArray()];

    private static async Task EndAsync(Browser browser, string path)
    {
        using var response = await browser.SendJsonAsync(HttpMethod.Delete, Api + path);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private sealed class RecordingWriter : ISettingsWriter
    {
        public SettingLayer? Layer { get; private set; }

        public IReadOnlyCollection<SettingChange> Changes { get; private set; } = [];

        public Task<Result<ChangeSettingsError>> ChangeAsync<TSettings>(
            SettingLayer layer,
            Action<SettingChanges<TSettings>> change,
            CancellationToken cancellationToken)
            where TSettings : class, new()
        {
            var changes = new SettingChanges<TSettings>();
            change(changes);
            (Layer, Changes) = (layer, changes.All);
            return Task.FromResult<Result<ChangeSettingsError>>(new Success());
        }

        public Task<Result<int, ChangeSettingsError>> CountTenantsToCorrectAsync<TSettings>(
            Action<SettingChanges<TSettings>> change,
            CancellationToken cancellationToken)
            where TSettings : class, new() => throw new NotSupportedException();
    }
}
