using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ManagingConnections(
    ConnectAppFixture fixture
) : IClassFixture<ConnectAppFixture>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_connection_is_listed_with_its_application_user_groups_and_tenant()
    {
        var app = fixture.App;
        var tokens = await app.ConnectAsync("lena", TestTenants.Globex, scope: "offline_access read");
        var user = await UserOfAsync(app, tokens);

        var listed = Assert.Single(await ListAsync(app, ConnectionScope.OfUser(user)));

        Assert.Equal(user.ToString(), listed.UserId);
        Assert.Equal(ConnectApp.ClientId, listed.ClientId);
        Assert.Equal(TestTenants.Globex, listed.TenantId);
        Assert.Equal(ApplicationKind.ApiClient, listed.Kind);
        Assert.Contains(ConnectApp.Read, listed.PermissionGroups);
        Assert.Equal(TimeSpan.Zero, listed.ConnectedAt.Offset);
        Assert.Equal(app.App.Time.GetUtcNow(), listed.ConnectedAt, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task A_scope_shows_only_its_own_connections()
    {
        var app = fixture.App;
        var mine = await UserOfAsync(app, await app.ConnectAsync("mia", TestTenants.Acme));
        var theirs = await UserOfAsync(app, await app.ConnectAsync("noor", TestTenants.Globex));

        Assert.Equal([mine.ToString()], (await ListAsync(app, ConnectionScope.OfUser(mine))).Select(c => c.UserId));
        var globex = await ListAsync(app, ConnectionScope.OfTenant(TenantId.Parse(TestTenants.Globex, null)));
        Assert.Contains(theirs.ToString(), globex.Select(c => c.UserId));
        Assert.DoesNotContain(mine.ToString(), globex.Select(c => c.UserId));
        var platform = (await ListAsync(app, ConnectionScope.Platform)).Select(c => c.UserId).ToList();
        Assert.Contains(mine.ToString(), platform);
        Assert.Contains(theirs.ToString(), platform);
    }

    [Fact]
    public async Task Ending_a_connection_stops_its_access_and_refresh_token_at_once()
    {
        var app = fixture.App;
        var tokens = await app.ConnectAsync("omar");
        var user = await UserOfAsync(app, tokens);
        var connection = Assert.Single(await ListAsync(app, ConnectionScope.OfUser(user)));

        Assert.True(await EndAsync(app, ConnectionScope.OfUser(user), connection.Id));

        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(tokens));
        using var refreshed = await app.RefreshAsync(tokens);
        Assert.Equal(HttpStatusCode.BadRequest, refreshed.StatusCode);
        Assert.Empty(await ListAsync(app, ConnectionScope.OfUser(user)));
        Assert.False(await EndAsync(app, ConnectionScope.OfUser(user), connection.Id));
    }

    [Fact]
    public async Task A_scope_cannot_end_a_connection_it_does_not_show()
    {
        var app = fixture.App;
        var tokens = await app.ConnectAsync("pia");
        var user = await UserOfAsync(app, tokens);
        var other = await UserOfAsync(app, await app.ConnectAsync("quin"));
        var connection = Assert.Single(await ListAsync(app, ConnectionScope.OfUser(user)));

        Assert.False(await EndAsync(app, ConnectionScope.OfUser(other), connection.Id));
        Assert.False(await EndAsync(
            app,
            ConnectionScope.OfTenant(TenantId.Parse(TestTenants.Initech, null)),
            connection.Id));

        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(tokens));
    }

    [Fact]
    public async Task Ending_all_of_a_tenant_leaves_the_other_tenants_connected()
    {
        var app = fixture.App;
        var inGlobex = await app.ConnectAsync("rex", TestTenants.Globex);
        var inAcme = await app.ConnectAsync("rex", TestTenants.Acme);
        var user = await UserOfAsync(app, inGlobex);

        await using var scope = app.App.Services.CreateAsyncScope();
        var ended = await scope.ServiceProvider.GetRequiredService<IApplicationConnections>().EndAllAsync(
            ConnectionScope.OfTenant(TenantId.Parse(TestTenants.Globex, null)),
            ConnectApp.ClientId,
            Cancel);

        Assert.True(ended >= 1);
        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(inGlobex));
        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(inAcme));
        Assert.Equal([TestTenants.Acme], (await ListAsync(app, ConnectionScope.OfUser(user))).Select(c => c.TenantId));
    }

    private static async Task<AppUserId> UserOfAsync(ConnectApp app, Tokens tokens) =>
        AppUserId.Parse((await app.WhoAmIAsync(tokens)).UserId!, null);

    private static async Task<IReadOnlyList<ApplicationConnection>> ListAsync(ConnectApp app, ConnectionScope scope)
    {
        await using var services = app.App.Services.CreateAsyncScope();
        return await services.ServiceProvider.GetRequiredService<IApplicationConnections>().ListAsync(scope, Cancel);
    }

    private static async Task<bool> EndAsync(ConnectApp app, ConnectionScope scope, Guid id)
    {
        await using var services = app.App.Services.CreateAsyncScope();
        return await services.ServiceProvider.GetRequiredService<IApplicationConnections>().EndAsync(scope, id, Cancel);
    }
}
