using Moderato.Modules.AuthorizationServer.Infrastructure.Database;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Notifications.Abstractions;
using Moderato.Notifications.Messaging;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class TellingTheUserAboutANewConnection(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_first_connection_of_an_application_in_a_tenant_queues_one_message_to_the_user()
    {
        await using var app = await ConnectApp.StartAsync(
            database,
            server: module => module.UseNewConnectionNotice(NewConnectionNotice.Notification));

        var tokens = await app.ConnectAsync("olga");
        await app.ConnectAsync("olga");

        var user = (await app.WhoAmIAsync(tokens)).UserId!;
        var queued = Assert.Single(await QueuedForAsync(app, user));
        Assert.Equal(ApplicationConnectedNotification.Key, queued.TypeKey);
        Assert.Equal(Guid.Parse(TestTenants.Acme), queued.TenantId);
        Assert.Contains(ConnectApp.ClientId, JsonSerializer.Serialize(queued), StringComparison.Ordinal);

        await app.ConnectAsync("olga", TestTenants.Globex);

        Assert.Equal(2, (await QueuedForAsync(app, user)).Count);
    }

    [Fact]
    public async Task An_app_that_chose_no_message_queues_none()
    {
        await using var app = await ConnectApp.StartAsync(database);

        var user = (await app.WhoAmIAsync(await app.ConnectAsync("piet"))).UserId!;

        Assert.Empty(await QueuedForAsync(app, user));
    }

    private static async Task<List<QueuedNotification>> QueuedForAsync(ConnectApp app, string user)
    {
        await using var scope = app.App.Services.CreateAsyncScope();
        var bodies = await scope.ServiceProvider.GetRequiredService<AuthorizationServerDbContext>().Database
            .SqlQuery<string>($"""
                SELECT CAST([Body] AS varchar(max)) AS [Value] FROM [oauth].[OutboxMessages]
                WHERE [PartitionKey] = {user}
                """)
            .ToListAsync(Cancel);
        return
        [
            .. bodies
                .Select(body => JsonSerializer.Deserialize<NotificationQueuedIntegrationEvent>(
                    body,
                    JsonSerializerOptions.Web)!)
                .Select(message => JsonSerializer.Deserialize<QueuedNotification>(message.Payload)!),
        ];
    }
}
