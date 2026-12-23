using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Combined.Tests.Fixtures;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Messaging.Abstractions;
using Moderato.Results;
using Moderato.Testing;

namespace Moderato.EntityFrameworkCore.Combined.Tests;

/// <summary>
/// One use case = one <c>SaveAggregateAsync</c>: the aggregate, its integration events and its audit records commit
/// together or not at all, and the version rises by exactly one per logical save, also when audit records of identity
/// rows need a second save inside the transaction.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class SavingAnAggregateWithAuditAndOutbox(
    OrdersDatabase database
) : IClassFixture<OrdersDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(Registration.DbContextFirst)]
    [InlineData(Registration.MessagingFirst)]
    public async Task A_new_aggregate_its_events_and_its_audit_records_commit_together(Registration registration)
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString, registration);
        var customer = $"Ada {registration}";

        var (orderId, order) = await PlaceAsync(app, customer, lines: 2);

        Assert.Equal(1, order.Version);
        Assert.Equal(1L, await VersionInDatabaseAsync(orderId));
        var messages = await database.ReadOutboxAsync();
        Assert.Single(
            messages,
            m => m.Type == OrdersModule.OrderPlaced && m.Body.Contains(customer, StringComparison.Ordinal));
        var trail = await database.ReadAuditTrailAsync();
        Assert.Single(trail, r => r.EntityType == "order" && r.EntityId == orderId.ToString());
        Assert.Equal(
            2,
            trail.Count(
                r => r.EntityType == "orderLine" && r.Changes.Any(
                    c => c.Field == "orderId" && c.NewValue?.Value == orderId.ToString())));
    }

    [Theory]
    [InlineData(Registration.DbContextFirst)]
    [InlineData(Registration.MessagingFirst)]
    public async Task Adding_a_child_with_an_identity_key_raises_the_version_by_exactly_one(Registration registration)
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString, registration);
        var (orderId, _) = await PlaceAsync(app, $"Grace {registration}", lines: 0);

        var saved = await ChangeAsync(
            app,
            orderId,
            loadedVersion: 1,
            row => row.Lines.Add(new OrderLineRow { Product = "Compiler", Quantity = 1 }));

        saved.Result.AssertSuccess();
        Assert.Equal((2L, 2L), (saved.Order.Version, await VersionInDatabaseAsync(orderId)));
        var trail = await database.ReadAuditTrailAsync();
        Assert.Single(
            trail,
            r => r.EntityType == "orderLine" && r.Changes.Any(
                c => c.Field == "orderId" && c.NewValue?.Value == orderId.ToString()));
        // a version bump is no change
        Assert.DoesNotContain(
            trail,
            r => r.EntityType == "order" && r.EntityId == orderId.ToString() && r.Action == "changed");
    }

    [Fact]
    public async Task Every_logical_save_raises_the_version_once()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        var (orderId, _) = await PlaceAsync(app, "Margaret", lines: 1);

        var second = await ChangeAsync(app, orderId, loadedVersion: 1, row =>
        {
            row.Customer = "Margaret Hamilton";
            row.Lines.Add(new OrderLineRow { Product = "Lunar module", Quantity = 1 });
        });
        var third = await ChangeAsync(
            app,
            orderId,
            loadedVersion: second.Order.Version,
            row => row.Customer = "M. Hamilton");

        Assert.Equal((2L, 3L, 3L), (second.Order.Version, third.Order.Version, await VersionInDatabaseAsync(orderId)));
    }

    [Fact]
    public async Task A_stale_aggregate_stores_nothing()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        var (orderId, _) = await PlaceAsync(app, "Barbara", lines: 0);
        (await ChangeAsync(
            app,
            orderId,
            loadedVersion: 1,
            row => row.Customer = "Barbara Liskov")).Result.AssertSuccess();
        var messagesBefore = (await database.ReadOutboxAsync()).Count;

        var stale = await ChangeAsync(app, orderId, loadedVersion: 1, row =>
        {
            row.Customer = "B. Liskov";
            row.Lines.Add(new OrderLineRow { Product = "CLU", Quantity = 1 });
        }, isPublishing: true);

        stale.Result.AssertFailure().Is<ConcurrencyConflictError>();
        Assert.Equal(1L, stale.Order.Version);
        Assert.Equal(
            ("Barbara Liskov", 2L),
            (
                await database.ScalarAsync<string>(
                    "SELECT Customer FROM orders.Orders WHERE Id = @id",
                    ("@id", orderId.Value)),
                await VersionInDatabaseAsync(orderId)));
        Assert.Equal(
            0,
            await database.ScalarAsync<int>(
                "SELECT COUNT(*) FROM orders.OrderLines WHERE OrderId = @id",
                ("@id", orderId.Value)));
        Assert.Equal(messagesBefore, (await database.ReadOutboxAsync()).Count);
    }

    [Fact]
    public async Task A_failing_second_save_rolls_back_the_aggregate_its_events_and_its_records()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString, services: services =>
            services.ConfigureDbContext<OrdersDbContext>(options => options.AddInterceptors(new FailTheSecondSave())));
        var messagesBefore = (await database.ReadOutboxAsync()).Count;
        var order = new Order();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => app.InTenantAsync(TestTenants.Acme, async (db, services) =>
        {
            var row = new OrderRow { Customer = "Rolled back" };
            db.Orders.Add(row);
            services.GetRequiredKeyedService<IOutbox>(OrdersModule.Name).Publish(
                new OrderPlacedIntegrationEvent("Rolled back"),
                "Rolled back");
            return await db.SaveAggregateAsync(row, order, Token);
        }));

        Assert.Equal(0L, order.Version);
        Assert.Equal(
            0,
            await database.ScalarAsync<int>(
                "SELECT COUNT(*) FROM orders.Orders WHERE Customer = @customer",
                ("@customer", "Rolled back")));
        Assert.Equal(messagesBefore, (await database.ReadOutboxAsync()).Count);
    }

    private static Task<(OrderId OrderId, Order Order)> PlaceAsync(OrdersApp app, string customer, int lines) =>
        app.InTenantAsync(TestTenants.Acme, async (db, services) =>
        {
            var order = new Order();
            var row = new OrderRow { Customer = customer };
            for (var i = 1; i <= lines; i++)
                row.Lines.Add(new OrderLineRow { Product = $"Product {i}", Quantity = i });
            db.Orders.Add(row);
            services.GetRequiredKeyedService<IOutbox>(OrdersModule.Name).Publish(
                new OrderPlacedIntegrationEvent(customer),
                customer);
            (await db.SaveAggregateAsync(row, order, Token)).AssertSuccess();
            return (row.Id, order);
        });

    /// <summary>
    /// The repository's <c>SaveAsync</c>: reload the root with its children, apply, save guarded by the loaded version.
    /// </summary>
    private static Task<(Result<ConcurrencyConflictError> Result, Order Order)> ChangeAsync(
        OrdersApp app, OrderId orderId, long loadedVersion, Action<OrderRow> change, bool isPublishing = false) =>
        app.InTenantAsync(TestTenants.Acme, async (db, services) =>
        {
            var order = new Order(loadedVersion);
            var row = await db.Orders.Include(o => o.Lines).SingleAsync(o => o.Id == orderId, Token);
            change(row);
            if (isPublishing)
                services.GetRequiredKeyedService<IOutbox>(OrdersModule.Name).Publish(
                    new OrderPlacedIntegrationEvent(row.Customer),
                    row.Customer);
            return (await db.SaveAggregateAsync(row, order, Token), order);
        });

    private Task<long> VersionInDatabaseAsync(OrderId orderId) =>
        database.ScalarAsync<long>("SELECT Version FROM orders.Orders WHERE Id = @id", ("@id", orderId.Value));

    /// <summary>Fails the audit interceptor's second save (the records of rows with identity keys).</summary>
    private sealed class FailTheSecondSave : SaveChangesInterceptor
    {
        private int _saves;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            ++_saves == 2
                ? throw new InvalidOperationException("The second save fails.")
                : ValueTask.FromResult(result);
    }
}
