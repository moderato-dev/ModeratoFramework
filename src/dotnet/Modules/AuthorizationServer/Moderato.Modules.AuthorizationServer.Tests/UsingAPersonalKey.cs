using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.Auditing.Abstractions;
using Moderato.MultiTenancy.Primitives;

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

        var refused = await Assert.ThrowsAsync<ArgumentException>(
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
    public async Task A_new_secret_replaces_the_old_one_and_keeps_name_and_permissions()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "jan");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        var again = await keys.RegenerateAsync(
            user,
            created.Key.Id,
            app.App.Time.GetUtcNow().AddDays(60),
            Cancel);

        Assert.NotNull(again);
        Assert.NotEqual(created.Secret, again.Secret);
        Assert.Equal(created.Key.Name, again.Key.Name);
        Assert.Equal(created.Key.PermissionGroups, again.Key.PermissionGroups);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(app, created.Secret));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(app, again.Secret));
    }

    [Fact]
    public async Task Only_the_owner_can_revoke_or_regenerate()
    {
        await using var app = await StartAsync();
        var (user, keys) = await UserAsync(app, "kim");
        var (other, _) = await UserAsync(app, "leo");
        var created = await keys.CreateAsync(user, "test", NewKey(app), Cancel);

        Assert.False(await keys.RevokeAsync(other, created.Key.Id, Cancel));
        Assert.Null(await keys.RegenerateAsync(other, created.Key.Id, app.App.Time.GetUtcNow().AddDays(1), Cancel));
        Assert.Empty(await keys.ListAsync(other, Cancel));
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

        await Assert.ThrowsAsync<ArgumentException>(() => keys.CreateAsync(user, "test", key, Cancel));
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

    private Task<ConnectApp> StartAsync(Action<TenantResolutionBuilder>? tenants = null) =>
        ConnectApp.StartAsync(
            database,
            server: module => module.AllowPersonalKeys(ConnectApp.Read),
            tenants: tenants,
            services: collection => collection.AddSingleton<ISecurityEventRecorder>(_events));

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
