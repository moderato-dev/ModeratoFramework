using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Settings;
using Moderato.Settings.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class EndingAConnection(
    ConnectAppFixture fixture
) : IClassFixture<ConnectAppFixture>
{
    private static readonly Dictionary<string, string?> RememberOneMinute = new()
    {
        ["Moderato:AuthorizationServer:RememberTokenCheckFor"] = "00:01:00",
    };

    [Fact]
    public async Task A_revoked_token_is_refused_at_the_next_call()
    {
        var app = fixture.App;
        var tokens = await app.ConnectAsync("ann");
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(tokens));

        using var revoked = await app.PostAsync(
            AuthorizationServerDefaults.RevocationPath,
            ("client_id", ConnectApp.ClientId),
            ("token", tokens.AccessToken));

        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        using var refused = await app.CallAsync(tokens);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Contains(
            "error=\"invalid_token\"",
            refused.Headers.WwwAuthenticate.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_ended_connection_is_refused_at_the_next_call_although_its_check_is_remembered()
    {
        await using var app = await ConnectApp.StartAsync(fixture, RememberOneMinute);
        var tokens = await app.ConnectAsync("hal");
        var other = await app.ConnectAsync("ivy");
        var id = AppUserId.Parse((await app.WhoAmIAsync(tokens)).UserId!, null);
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(tokens));
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(other));

        // In a scope of its own: as another instance would, nothing tells the remembered checks.
        await using (var scope = app.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IApplicationConnections>().EndAllAsync(
                ConnectionScope.OfUser(id),
                clientId: null,
                TestContext.Current.CancellationToken);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(tokens));
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(other));
    }

    [Fact]
    public async Task A_revoked_token_is_refused_at_the_next_call_although_its_check_is_remembered()
    {
        await using var app = await ConnectApp.StartAsync(fixture, RememberOneMinute);
        var tokens = await app.ConnectAsync("jan");
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(tokens));

        using var revoked = await app.PostAsync(
            AuthorizationServerDefaults.RevocationPath,
            ("client_id", ConnectApp.ClientId),
            ("token", tokens.AccessToken));

        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(tokens));
    }

    [Fact]
    public async Task A_blocked_user_is_refused_at_the_next_call_when_nothing_is_remembered()
    {
        var app = fixture.App;
        var tokens = await app.ConnectAsync("ben");
        var me = await app.WhoAmIAsync(tokens);

        await app.SetEnabledAsync(me.UserId, isEnabled: false);

        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(tokens));
    }

    [Fact]
    public async Task A_blocked_user_is_refused_once_the_remembered_check_has_ended()
    {
        await using var app = await ConnectApp.StartAsync(fixture, RememberOneMinute);
        var tokens = await app.ConnectAsync("cas");
        var me = await app.WhoAmIAsync(tokens);

        await app.SetEnabledAsync(me.UserId, isEnabled: false);
        app.App.Time.Advance(TimeSpan.FromSeconds(59));
        var withinTheMinute = await app.StatusOfCallAsync(tokens);
        app.App.Time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(HttpStatusCode.OK, withinTheMinute);
        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(tokens));
    }

    [Fact]
    public async Task A_remembered_check_does_not_outlive_the_token()
    {
        await using var app = await ConnectApp.StartAsync(
            fixture,
            new Dictionary<string, string?>(RememberOneMinute)
            {
                ["Moderato:AuthorizationServer:MaximumLifetimes:AccessToken"] = "00:00:30",
            });
        var tokens = await app.ConnectAsync("dan");
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(tokens));

        app.App.Time.Advance(TimeSpan.FromSeconds(31));

        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(tokens));
    }

    [Fact]
    public async Task The_refresh_token_of_a_blocked_user_stops_working_for_good()
    {
        await using var app = await ConnectApp.StartAsync(fixture, RememberOneMinute);
        var tokens = await app.ConnectAsync("eve");
        var me = await app.WhoAmIAsync(tokens);

        await app.SetEnabledAsync(me.UserId, isEnabled: false);
        using var blocked = await app.RefreshAsync(tokens);
        await app.SetEnabledAsync(me.UserId, isEnabled: true);
        using var unblocked = await app.RefreshAsync(tokens);

        Assert.Equal(Errors.InvalidGrant, await ConnectApp.ErrorInAsync(blocked));
        Assert.Equal(Errors.InvalidGrant, await ConnectApp.ErrorInAsync(unblocked));
    }

    [Fact]
    public async Task Ending_all_connections_of_a_user_leaves_those_of_others()
    {
        var app = fixture.App;
        var alice = await app.ConnectAsync("fay");
        var bob = await app.ConnectAsync("bob");
        var id = AppUserId.Parse((await app.WhoAmIAsync(alice)).UserId!, null);

        await using (var scope = app.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IUserConnections>().EndAllAsync(
                id,
                TestContext.Current.CancellationToken);
        }

        using var refresh = await app.RefreshAsync(alice);
        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(alice));
        Assert.Equal(HttpStatusCode.BadRequest, refresh.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(bob));
    }

    [Fact]
    public async Task Another_password_ends_the_connections_and_the_application_must_ask_again()
    {
        await using var app = await ConnectApp.StartAsync(
            fixture,
            server: server => server.UseConsentMemory(ConsentMemory.RememberUntilChanged));
        const string client = "asks-after-password";
        await app.RegisterAsync(ConnectApp.Desktop with { ClientId = client, IsTrusted = false });
        var tokens = await app.ConnectAsync("kim", clientId: client);
        var other = await app.ConnectAsync("lou");

        await ChangePasswordAsync(app, tokens);

        using var refresh = await app.RefreshAsync(tokens, client);
        using var browser = await app.SignInAsync("kim");
        using var again = await browser.NavigateAsync(
            ConnectApp.AuthorizeUrl(("client_id", client), ("scope", "offline_access")));
        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(tokens));
        Assert.Equal(Errors.InvalidGrant, await ConnectApp.ErrorInAsync(refresh));
        Assert.True(ConnectApp.IsAskingTheUser(again));
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(other));
    }

    [Theory]
    [InlineData("false", null, HttpStatusCode.OK)]
    [InlineData("false", "true", HttpStatusCode.Unauthorized)]
    [InlineData("true", "false", HttpStatusCode.Unauthorized)]   // a tenant can only be stricter
    public async Task The_setting_decides_whether_a_connection_outlives_the_password(
        string platform,
        string? tenant,
        HttpStatusCode expected)
    {
        var admin = new AdminChoices();
        const string key = $"{ConnectionSettings.Section}:{nameof(ConnectionSettings.IsEndedByPasswordChange)}";
        await using var app = await ConnectApp.StartAsync(
            fixture,
            services: services => services.AddSingleton<ISettingValueSource>(admin));
        admin.SetKey(SettingLayer.Platform, ISettingValueSource.PlatformScope, key, platform);
        if (tenant is not null)
            admin.SetKey(SettingLayer.Tenant, TestTenants.Acme, key, tenant);
        var tokens = await app.ConnectAsync("mia");

        await ChangePasswordAsync(app, tokens);

        Assert.Equal(expected, await app.StatusOfCallAsync(tokens));
    }

    [Fact]
    public async Task Blocking_a_user_ends_the_connections_for_good()
    {
        var app = fixture.App;
        var tokens = await app.ConnectAsync("gil");
        var id = AppUserId.Parse((await app.WhoAmIAsync(tokens)).UserId!, null);

        // As the identity module does when a user is blocked; this user is not, as after unblocking.
        await using (var scope = app.App.Services.CreateAsyncScope())
        {
            foreach (var access in scope.ServiceProvider.GetServices<IUserAccessEnder>())
                await access.EndAsync(id, TestContext.Current.CancellationToken);
        }

        using var refresh = await app.RefreshAsync(tokens);
        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(tokens));
        Assert.Equal(Errors.InvalidGrant, await ConnectApp.ErrorInAsync(refresh));
    }

    // As the identity module does after the password changed.
    private static async Task ChangePasswordAsync(ConnectApp app, Tokens tokens)
    {
        var id = AppUserId.Parse((await app.WhoAmIAsync(tokens)).UserId!, null);
        await using var scope = app.App.Services.CreateAsyncScope();
        foreach (var access in scope.ServiceProvider.GetServices<IUserAccessEnder>())
            await access.EndAfterPasswordChangeAsync(id, TestContext.Current.CancellationToken);
    }
}
