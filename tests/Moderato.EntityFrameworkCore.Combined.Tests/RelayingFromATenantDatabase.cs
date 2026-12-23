using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Combined.Tests.Fixtures;
using Moderato.Messaging.Abstractions;

namespace Moderato.EntityFrameworkCore.Combined.Tests;

/// <summary>
/// Outbox and inbox rows are not tenant-owned: the relay leases and marks them in host scope; the pump restores the
/// tenant of the message, so the consumer's tenant-owned writes and its inbox row commit in that tenant's scope.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RelayingFromATenantDatabase(
    OrdersDatabase database
) : IClassFixture<OrdersDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_relay_sends_in_host_scope_and_the_consumer_writes_in_the_tenant_of_the_message()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        await PlaceAsync(app, TestTenants.Acme, "Ada (relayed)");

        await app.RelayAsync();

        Assert.Equal(
            Guid.Parse(TestTenants.Acme),
            await database.ScalarAsync<Guid>(
                "SELECT TenantId FROM invoicing.Invoices WHERE Customer = @customer",
                ("@customer", "Ada (relayed)")));
        Assert.Equal(0, await database.ScalarAsync<int>("SELECT COUNT(*) FROM orders.OutboxMessages"));
        Assert.Equal(
            await database.ScalarAsync<int>("SELECT COUNT(*) FROM invoicing.Invoices"),
            await database.ScalarAsync<int>(
                "SELECT COUNT(*) FROM invoicing.InboxMessages WHERE Subscription = @subscription",
                ("@subscription", $"invoicing.{OrdersModule.OrderPlaced}")));
    }

    [Fact]
    public async Task Audit_records_reach_their_subscriber_in_the_tenant_of_the_change()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        await PlaceAsync(app, TestTenants.Globex, "Grace (relayed)");

        await app.RelayAsync();

        var received = app.Services.GetRequiredService<AuditProbe>().Received;
        var (record, scopeTenant) = Assert.Single(
            received,
            r => r.Record.EntityType == "order" && r.Record.Changes.Any(c => c.NewValue?.Value == "Grace (relayed)"));
        var globex = (Guid?)Guid.Parse(TestTenants.Globex);
        Assert.Equal((globex, globex, "user-42"), (record.TenantId, scopeTenant, record.UserId));
    }

    private static Task<OrderId> PlaceAsync(OrdersApp app, string tenantId, string customer) =>
        app.InTenantAsync(tenantId, async (db, services) =>
        {
            var row = new OrderRow { Customer = customer };
            db.Orders.Add(row);
            services.GetRequiredKeyedService<IOutbox>(OrdersModule.Name).Publish(
                new OrderPlacedIntegrationEvent(customer),
                customer);
            await db.SaveChangesAsync(Token);
            return row.Id;
        });
}
