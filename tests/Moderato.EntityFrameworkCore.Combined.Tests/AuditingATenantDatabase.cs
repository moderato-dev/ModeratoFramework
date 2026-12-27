using Microsoft.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.Combined.Tests.Fixtures;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.Combined.Tests;

/// <summary>
/// The tenant write guard and the audit interceptor on one DbContext, in either order: records carry the tenant stamped
/// on the row, never the tenant column as a field change, and a write the guard refuses leaves nothing behind.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AuditingATenantDatabase(
    OrdersDatabase database
) : IClassFixture<OrdersDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(Registration.DbContextFirst)]
    [InlineData(Registration.MessagingFirst)]
    [InlineData(Registration.OutboxOutsideMessaging)]
    public async Task Records_carry_the_tenant_of_the_row(Registration registration)
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString, registration);

        var orderId = await PlaceAsync(app, TestTenants.Acme, $"Ada {registration}");

        var created = Assert.Single(await RecordsOfAsync(orderId));
        Assert.Equal(("created", (Guid?)Guid.Parse(TestTenants.Acme)), (created.Action, created.TenantId));
        Assert.Equal(
            Guid.Parse(TestTenants.Acme),
            await database.ScalarAsync<Guid>(
                "SELECT TenantId FROM orders.Orders WHERE Id = @id",
                ("@id", orderId.Value)));
    }

    [Theory]
    [InlineData(Registration.DbContextFirst)]
    [InlineData(Registration.MessagingFirst)]
    [InlineData(Registration.OutboxOutsideMessaging)]
    public async Task The_tenant_column_is_never_a_field_change(Registration registration)
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString, registration);
        var orderId = await PlaceAsync(app, TestTenants.Acme, $"Grace {registration}");

        var lineId = await app.InTenantAsync(TestTenants.Acme, async (db, _) =>
        {
            var row = await db.Orders.SingleAsync(o => o.Id == orderId, Token);
            var line = new OrderLineRow { Product = "Compiler", Quantity = 1 };
            row.Customer = $"Grace Hopper {registration}";   // recorded before the save
            row.Lines.Add(line);                               // identity key: recorded after the insert
            await db.SaveChangesAsync(Token);
            return line.Id;
        });

        var records = await RecordsOfAsync(orderId);
        Assert.Equal(["created", "changed"], records.Select(r => r.Action));
        Assert.All(records, record => Assert.Equal(["customer"], record.Changes.Select(c => c.Field)));
        var line = Assert.Single(
            await database.ReadAuditTrailAsync(),
            r => r.EntityType == "orderLine" && r.EntityId == lineId.ToString());
        Assert.Equal(
            ["orderId", "product", "quantity"],
            line.Changes.Select(c => c.Field).Order(StringComparer.Ordinal));
        Assert.Equal(Guid.Parse(TestTenants.Acme), line.TenantId);
    }

    [Fact]
    public async Task Records_of_host_maintenance_carry_the_tenant_of_the_row()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);

        var orderId = await app.InHostScopeAsync(async (db, _) =>
        {
            using (db.TenantIsolation.BypassForHostMaintenance("Tenant data migration: default order"))
            {
                var row = new OrderRow { Customer = "Default order" };
                db.Orders.Add(row);
                db.Entry(row).Property(TenantOwnership.TenantIdProperty).CurrentValue = TenantId.Parse(
                    TestTenants.Acme,
                    null);
                await db.SaveChangesAsync(Token);
                return row.Id;
            }
        });

        var created = Assert.Single(await RecordsOfAsync(orderId));
        Assert.Equal(Guid.Parse(TestTenants.Acme), created.TenantId);
    }

    [Theory]
    [InlineData(Registration.DbContextFirst)]
    [InlineData(Registration.MessagingFirst)]
    public async Task A_write_the_tenant_guard_refuses_does_not_swallow_the_next_save(Registration registration)
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString, registration);
        var orderId = await PlaceAsync(app, TestTenants.Acme, $"Before a refused write {registration}");
        var repaired = $"Repaired after a refused write {registration}";

        await app.InHostScopeAsync(async (db, _) =>
        {
            // identity key: the audit needs a second save
            var refused = new OrderRow { Customer = $"Written in host scope {registration}" };
            db.Orders.Add(refused);
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Token));

            // The caller recovers on the same DbContext: drops the bad row, repairs an existing row as host
            // maintenance.
            db.Entry(refused).State = EntityState.Detached;
            using (db.TenantIsolation.BypassForHostMaintenance("Repair after a refused write"))
            {
                var row = await db.Orders.SingleAsync(o => o.Id == orderId, Token);
                row.Customer = repaired;
                return await db.SaveChangesAsync(Token);
            }
        });

        Assert.Equal(
            repaired,
            await database.ScalarAsync<string>(
                "SELECT Customer FROM orders.Orders WHERE Id = @id",
                ("@id", orderId.Value)));
        Assert.Single(
            await RecordsOfAsync(orderId),
            r => r.Action == "changed" && r.TenantId == Guid.Parse(TestTenants.Acme));
        Assert.DoesNotContain(
            await database.ReadAuditTrailAsync(),
            r => r.Changes.Any(c => c.NewValue?.Value == $"Written in host scope {registration}"));
    }

    [Theory]
    [InlineData(Registration.DbContextFirst)]
    [InlineData(Registration.MessagingFirst)]
    public async Task A_write_the_tenant_guard_refuses_leaves_no_transaction_and_no_record_behind(
        Registration registration)
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString, registration);
        var orderId = await PlaceAsync(app, TestTenants.Acme, $"Untouched {registration}");

        var isInTransaction = await app.InHostScopeAsync(async (db, _) =>
        {
            db.Orders.Add(new OrderRow { Customer = $"Refused {registration}" });
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Token));
            db.ChangeTracker.Clear();

            using (db.TenantIsolation.BypassForHostMaintenance("Read after a refused write"))
            {
                Assert.NotNull(await db.Orders.SingleOrDefaultAsync(o => o.Id == orderId, Token));
                await db.SaveChangesAsync(Token);   // nothing to save
            }

            return db.Database.CurrentTransaction is not null;
        });

        Assert.False(isInTransaction);
        Assert.DoesNotContain(
            await database.ReadAuditTrailAsync(),
            r => r.Changes.Any(c => c.NewValue?.Value == $"Refused {registration}"));
    }

    private static Task<OrderId> PlaceAsync(OrdersApp app, string tenantId, string customer) =>
        app.InTenantAsync(tenantId, async (db, _) =>
        {
            var row = new OrderRow { Customer = customer };
            db.Orders.Add(row);
            await db.SaveChangesAsync(Token);
            return row.Id;
        });

    private async Task<IReadOnlyList<AuditRecordedIntegrationEvent>> RecordsOfAsync(OrderId orderId) =>
        [
            .. (await database.ReadAuditTrailAsync()).Where(
                r => r.EntityType == "order" && r.EntityId == orderId.ToString())
        ];
}
