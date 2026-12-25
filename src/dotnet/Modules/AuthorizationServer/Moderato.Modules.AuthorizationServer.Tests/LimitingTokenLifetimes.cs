using Moderato.AspNetCore.Identity;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class LimitingTokenLifetimes(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    private const string Section = "Moderato:AuthorizationServer";

    [Theory]
    [InlineData(null, null, 60)]
    [InlineData("00:30:00", null, 30)]
    [InlineData("00:30:00", "00:10:00", 10)]
    [InlineData("00:30:00", "02:00:00", 30)]
    [InlineData("02:00:00", null, 60)]
    [InlineData(null, "00:10:00", 10)]
    public async Task A_lower_level_only_shortens_an_access_token(string? platform, string? tenant, int minutes)
    {
        await using var app = await ConnectApp.StartAsync(database, new Dictionary<string, string?>
        {
            [$"{Section}:PlatformMaximumLifetimes:AccessToken"] = platform,
            [$"{Section}:TenantMaximumLifetimes:{TestTenants.Acme}:AccessToken"] = tenant,
        });

        Assert.Equal(TimeSpan.FromMinutes(minutes), (await app.ConnectAsync("alice")).ExpiresIn);
    }

    [Fact]
    public async Task A_limit_of_a_tenant_is_not_for_another_tenant()
    {
        await using var app = await ConnectApp.StartAsync(database, new Dictionary<string, string?>
        {
            [$"{Section}:TenantMaximumLifetimes:{TestTenants.Globex}:AccessToken"] = "00:10:00",
        });

        Assert.Equal(TimeSpan.FromHours(1), (await app.ConnectAsync("alice")).ExpiresIn);
        Assert.Equal(TimeSpan.FromMinutes(10), (await app.ConnectAsync("gina", TestTenants.Globex)).ExpiresIn);
    }

    [Theory]
    [InlineData("client-short", 5, 5)]
    [InlineData("client-long", 600, 60)]
    public async Task A_client_with_its_own_lifetime_stays_within_the_maximum(string client, int own, int minutes)
    {
        await using var app = await ConnectApp.StartAsync(database);
        await app.RegisterClientAsync(client, ConsentTypes.Implicit, TimeSpan.FromMinutes(own));

        Assert.Equal(TimeSpan.FromMinutes(minutes), (await app.ConnectAsync("alice", clientId: client)).ExpiresIn);
    }

    [Fact]
    public async Task Refreshing_does_not_extend_a_connection_past_the_tenants_maximum()
    {
        await using var app = await ConnectApp.StartAsync(database, new Dictionary<string, string?>
        {
            [$"{Section}:TenantMaximumLifetimes:{TestTenants.Acme}:RefreshToken"] = "2.00:00:00",
        });
        var tokens = await app.ConnectAsync("alice");

        app.App.Time.Advance(TimeSpan.FromDays(1.99));
        using var before = await app.RefreshAsync(tokens);
        var last = await ConnectApp.TokensInAsync(before);
        app.App.Time.Advance(TimeSpan.FromDays(0.02));
        using var after = await app.RefreshAsync(last);

        Assert.True(last.ExpiresIn < TimeSpan.FromMinutes(15), $"{last.ExpiresIn}");
        Assert.Equal(Errors.InvalidGrant, await ConnectApp.ErrorInAsync(after));
    }

    [Fact]
    public async Task A_client_that_does_not_refresh_for_a_while_is_no_longer_connected()
    {
        await using var app = await ConnectApp.StartAsync(database, new Dictionary<string, string?>
        {
            [$"{Section}:MaximumLifetimes:UnusedRefreshToken"] = "7.00:00:00",
            [$"{Section}:TenantMaximumLifetimes:{TestTenants.Acme}:UnusedRefreshToken"] = "2.00:00:00",
        });
        var tokens = await app.ConnectAsync("alice");

        app.App.Time.Advance(TimeSpan.FromDays(1.5));
        using var first = await app.RefreshAsync(tokens);
        app.App.Time.Advance(TimeSpan.FromDays(1.5));
        using var second = await app.RefreshAsync(await ConnectApp.TokensInAsync(first));
        var last = await ConnectApp.TokensInAsync(second);
        app.App.Time.Advance(TimeSpan.FromDays(2.1));
        using var tooLate = await app.RefreshAsync(last);

        Assert.Equal(Errors.InvalidGrant, await ConnectApp.ErrorInAsync(tooLate));
    }

    [Fact]
    public async Task A_shorter_maximum_also_ends_a_connection_that_exists()
    {
        var users = new InMemoryAppUserStore();
        await using var first = await ConnectApp.StartAsync(
            database,
            users: users,
            server: server => server.UseCertificates(_ => Certificates));
        var tokens = await first.ConnectAsync("alice");

        await using var stricter = await ConnectApp.StartAsync(
            database,
            new Dictionary<string, string?> { [$"{Section}:PlatformMaximumLifetimes:RefreshToken"] = "01:00:00" },
            users,
            server => server.UseCertificates(_ => Certificates));
        stricter.App.Time.Advance(TimeSpan.FromHours(2));
        using var refused = await stricter.RefreshAsync(tokens);

        Assert.Equal(Errors.InvalidGrant, await ConnectApp.ErrorInAsync(refused));
    }

    private static readonly AuthorizationServerCertificates Certificates =
        TestCertificates.Both(TestCertificates.Create(2040));
}
