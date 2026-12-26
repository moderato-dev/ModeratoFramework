using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.AuthorizationServer.Infrastructure.Database;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RemovingUnusedClients(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    private static readonly TimeSpan MoreThanADay = TimeSpan.FromHours(25);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_day_without_a_connection_starts_when_the_last_connection_is_gone()
    {
        await using var app = await ConnectApp.StartAsync(database);
        var cleanup = await CleanupOfAsync(app);
        var client = await RegisterAsync(app);
        await ConnectAsync(app, client);
        await cleanup.RunAsync(Cancel);

        app.App.Time.Advance(TimeSpan.FromDays(20));
        await DisconnectAsync(app, client);
        await cleanup.RunAsync(Cancel);
        Assert.Equal([client], await LeftOfAsync(app, client));

        app.App.Time.Advance(MoreThanADay);
        await cleanup.RunAsync(Cancel);
        Assert.Empty(await LeftOfAsync(app, client));
    }

    [Fact]
    public async Task A_new_connection_starts_the_day_again()
    {
        await using var app = await ConnectApp.StartAsync(database);
        var cleanup = await CleanupOfAsync(app);
        var client = await RegisterAsync(app);
        await cleanup.RunAsync(Cancel);
        await ConnectAsync(app, client);
        await cleanup.RunAsync(Cancel);

        app.App.Time.Advance(TimeSpan.FromDays(20));
        await DisconnectAsync(app, client);
        await cleanup.RunAsync(Cancel);

        Assert.Equal([client], await LeftOfAsync(app, client));
    }

    [Fact]
    public async Task A_client_that_connects_while_others_are_removed_stays()
    {
        var hook = new AfterRemovingAClient();
        await using var app = await ConnectApp.StartAsync(
            database,
            services: services => services.ConfigureDbContext<AuthorizationServerDbContext>(
                options => options.AddInterceptors(hook)));
        var cleanup = await CleanupOfAsync(app);
        var (one, other) = (await RegisterAsync(app), await RegisterAsync(app));
        await cleanup.RunAsync(Cancel);
        app.App.Time.Advance(MoreThanADay);
        hook.Act = async () =>
        {
            foreach (var left in await LeftOfAsync(app, one, other))
                await ConnectAsync(app, left);
        };

        await cleanup.RunAsync(Cancel);

        Assert.True(hook.HasActed);
        Assert.NotEmpty(await LeftOfAsync(app, one, other));
    }

    // Stopped: only the test runs it, not the clock too.
    private static async Task<TokenCleanup> CleanupOfAsync(ConnectApp app)
    {
        var cleanup = app.App.Services.GetRequiredService<TokenCleanup>();
        await cleanup.StopAsync(Cancel);
        return cleanup;
    }

    private static async Task<string> RegisterAsync(ConnectApp app) =>
        (await app.App.Services.GetRequiredService<SelfRegisteredClients>().RegisterAsync(
            new ClientMetadata(null, [new Uri(ConnectApp.RedirectUri)]),
            Cancel)).ClientId;

    private static async Task<IReadOnlyList<string>> LeftOfAsync(ConnectApp app, params string[] clientIds) =>
        [.. (await app.Applications.ListAsync(Cancel)).Select(client => client.ClientId).Intersect(clientIds)];

    // As the token endpoint does: a remembered consent (Permanent) is no connection.
    private static async Task ConnectAsync(ConnectApp app, string clientId)
    {
        await using var scope = app.App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>().CreateAsync(
            new OpenIddictAuthorizationDescriptor
            {
                ApplicationId = await IdOfAsync(scope.ServiceProvider, clientId),
                CreationDate = app.App.Time.GetUtcNow(),
                Status = Statuses.Valid,
                Subject = "ada",
                Type = AuthorizationTypes.AdHoc,
            },
            Cancel);
    }

    private static async Task DisconnectAsync(ConnectApp app, string clientId)
    {
        await using var scope = app.App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>()
            .RevokeByApplicationIdAsync(await IdOfAsync(scope.ServiceProvider, clientId), Cancel);
    }

    private static async Task<string> IdOfAsync(IServiceProvider services, string clientId)
    {
        var manager = services.GetRequiredService<IOpenIddictApplicationManager>();
        return (await manager.GetIdAsync((await manager.FindByClientIdAsync(clientId, Cancel))!, Cancel))!;
    }
}
