using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Combined.Tests.Fixtures;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.Results;
using Moderato.Testing;

namespace Moderato.EntityFrameworkCore.Combined.Tests;

/// <summary>
/// EF Core maps the aggregate itself, its children are an owned child table (ADR-0050): the version, the audit columns
/// and the tenant column work on the root table and on the child table alike.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MappingTheAggregateDirectly(
    OrdersDatabase database
) : IClassFixture<OrdersDatabase>
{
    private static readonly DateTimeOffset Opened = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_new_aggregate_stores_version_one_on_the_root()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);

        var (basketId, version) = await OpenAsync(app, "Ada", lines: 2);

        Assert.Equal((1L, 1L), (version, await RootAsync<long>("Version", basketId)));
    }

    [Fact]
    public async Task The_root_and_its_child_rows_get_the_tenant_of_the_scope()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);

        var (basketId, _) = await OpenAsync(app, "Grace", lines: 2);

        Assert.Equal(Guid.Parse(TestTenants.Acme), await RootAsync<Guid>("TenantId", basketId));
        Assert.Equal(2, await LinesAsync($"TenantId = '{TestTenants.Acme}'", basketId));
    }

    [Fact]
    public async Task The_root_and_its_child_rows_get_created_and_changed_at_and_by()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);

        var (basketId, _) = await OpenAsync(app, "Margaret", lines: 2);

        Assert.Equal((Opened, "user-42", Opened, "user-42"), (
            await RootAsync<DateTimeOffset>("CreatedAt", basketId), await RootAsync<string>("CreatedBy", basketId),
            await RootAsync<DateTimeOffset>("ChangedAt", basketId), await RootAsync<string>("ChangedBy", basketId)));
        Assert.Equal(2, await LinesAsync(
            "CreatedAt = @opened AND CreatedBy = 'user-42' AND ChangedAt = @opened AND ChangedBy = 'user-42'",
            basketId));
    }

    [Fact]
    public async Task Changing_only_a_child_raises_the_root_version_and_stamps_the_child_as_changed()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        var (basketId, _) = await OpenAsync(app, "Barbara", lines: 2);
        app.Time.Advance(TimeSpan.FromHours(1));

        var saved = await ChangeAsync(app, basketId, basket => basket.ChangeQuantity("Product 1", 5), userId: "user-7");

        saved.Result.AssertSuccess();
        Assert.Equal((2L, 2L), (saved.Version, await RootAsync<long>("Version", basketId)));
        Assert.Equal(1, await LinesAsync(
            "Product = 'Product 1' AND Quantity = 5 AND CreatedAt = @opened AND CreatedBy = 'user-42' AND ChangedAt > "
            + "@opened AND ChangedBy = 'user-7'",
            basketId));
        Assert.Equal(1, await LinesAsync("Product = 'Product 2' AND ChangedAt = @opened", basketId));
    }

    [Fact]
    public async Task A_stale_change_of_a_child_is_a_conflict_and_stores_nothing()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        var (basketId, _) = await OpenAsync(app, "Frances", lines: 1);

        var stale = await app.InTenantAsync(TestTenants.Acme, async (db, _) =>
        {
            var basket = await db.Baskets.SingleAsync(b => b.Id == basketId, Token);
            (await ChangeAsync(app, basketId, other => other.Rename("Frances Allen"))).Result.AssertSuccess();
            basket.ChangeQuantity("Product 1", 9);
            return await db.SaveAggregateAsync(basket, Token);
        });

        stale.AssertFailure().Is<ConcurrencyConflictError>();
        Assert.Equal(2L, await RootAsync<long>("Version", basketId));
        Assert.Equal(0, await LinesAsync("Quantity = 9", basketId));
    }

    [Fact]
    public async Task Loading_the_aggregate_loads_its_children_and_removing_one_deletes_its_row()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        var (basketId, _) = await OpenAsync(app, "Hedy", lines: 2);

        var saved = await ChangeAsync(app, basketId, basket =>
        {
            Assert.Equal(["Product 1", "Product 2"], basket.Lines.Select(l => l.Product));
            basket.Remove("Product 1");
        });

        saved.Result.AssertSuccess();
        Assert.Equal(1, await LinesAsync("1 = 1", basketId));
    }

    [Fact]
    public async Task An_aggregate_created_with_a_change_of_another_is_stored_in_the_same_save()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        var (basketId, _) = await OpenAsync(app, "Karen", lines: 1);

        var created = await app.InTenantAsync(TestTenants.Acme, async (db, _) =>
        {
            var basket = await db.Baskets.SingleAsync(b => b.Id == basketId, Token);
            basket.Rename("Karen Jones");
            var second = Basket.Open("Karen");
            second.Add("Product 1", 1);
            db.AddAggregate(second);
            (await db.SaveAggregateAsync(basket, Token)).AssertSuccess();
            return second;
        });

        Assert.Equal((1L, 1L), (created.Version, await RootAsync<long>("Version", created.Id)));
        Assert.Equal(1, await LinesAsync("1 = 1", created.Id));
        Assert.Equal(2L, (await ChangeAsync(app, created.Id, basket => basket.Rename("Karen S."))).Version);
    }

    [Fact]
    public async Task An_aggregate_created_with_a_change_that_conflicts_is_not_stored()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        var (basketId, _) = await OpenAsync(app, "Margaret", lines: 1);

        var saved = await app.InTenantAsync(TestTenants.Acme, async (db, _) =>
        {
            var basket = await db.Baskets.SingleAsync(b => b.Id == basketId, Token);
            (await ChangeAsync(app, basketId, other => other.Rename("Margaret H."))).Result.AssertSuccess();
            basket.Rename("Margaret Hamilton");
            db.AddAggregate(Basket.Open("Not stored"));
            return await db.SaveAggregateAsync(basket, Token);
        });

        saved.AssertFailure().Is<ConcurrencyConflictError>();
        Assert.Equal(
            0,
            await database.ScalarAsync<int>("SELECT COUNT(*) FROM orders.Baskets WHERE Customer = 'Not stored'"));
    }

    [Fact]
    public async Task A_marked_aggregate_gets_a_new_version_with_the_save_of_another_once()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        var (guardId, _) = await OpenAsync(app, "Guard", lines: 1);
        var (basketId, _) = await OpenAsync(app, "Annie", lines: 1);

        var version = await app.InTenantAsync(TestTenants.Acme, async (db, _) =>
        {
            var guard = await db.Baskets.SingleAsync(b => b.Id == guardId, Token);
            var basket = await db.Baskets.SingleAsync(b => b.Id == basketId, Token);
            guard.GuardAnother();
            basket.Rename("Annie Easley");
            (await db.SaveAggregateAsync(basket, Token)).AssertSuccess();
            (await db.SaveAggregateAsync(basket, Token)).AssertSuccess();
            return guard.Version;
        });

        Assert.Equal((2L, 2L), (version, await RootAsync<long>("Version", guardId)));
        Assert.Equal(3L, await RootAsync<long>("Version", basketId));
    }

    [Fact]
    public async Task Of_two_saves_that_mark_the_same_aggregate_the_second_conflicts_and_stores_nothing()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        var (guardId, _) = await OpenAsync(app, "Guard", lines: 1);

        var (second, version) = await app.InTenantAsync(TestTenants.Acme, async (db, _) =>
        {
            var guard = await db.Baskets.SingleAsync(b => b.Id == guardId, Token);
            (await ChangeAsync(app, guardId, other => other.GuardAnother())).Result.AssertSuccess();
            guard.GuardAnother();
            return (await db.SaveAggregateAsync(Basket.Open("Too late"), Token), guard.Version);
        });

        second.AssertFailure().Is<ConcurrencyConflictError>();
        Assert.Equal((1L, 2L), (version, await RootAsync<long>("Version", guardId)));
        Assert.Equal(
            0,
            await database.ScalarAsync<int>("SELECT COUNT(*) FROM orders.Baskets WHERE Customer = 'Too late'"));
    }

    [Fact]
    public async Task The_events_of_every_aggregate_in_the_save_are_taken_and_forgotten_ones_stop_the_save()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        var (guardId, _) = await OpenAsync(app, "Guard", lines: 1);

        await app.InTenantAsync(TestTenants.Acme, async (db, _) =>
        {
            var guard = await db.Baskets.SingleAsync(b => b.Id == guardId, Token);
            var saved = Basket.Open("Saved");
            var added = Basket.Open("Added");
            guard.GuardAnother();
            foreach (var basket in (Basket[])[added, guard, saved])
                basket.Order();
            db.AddAggregate(added);

            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveAggregateAsync(saved, Token));

            var events = db.DequeueEvents(saved).Cast<BasketOrdered>().Select(e => e.Customer).ToArray();
            Assert.Equal("Saved", events[0]);
            Assert.Equal(["Added", "Guard", "Saved"], events.Order(StringComparer.Ordinal));
            Assert.Empty(db.DequeueEvents(saved));
            (await db.SaveAggregateAsync(saved, Token)).AssertSuccess();
            return saved.Version;
        });
    }

    [Fact]
    public async Task Another_tenant_does_not_see_the_aggregate()
    {
        await using var app = await OrdersApp.StartAsync(database.ConnectionString);
        var (basketId, _) = await OpenAsync(app, "Radia", lines: 1);

        var found = await app.InTenantAsync(
            TestTenants.Globex,
            (db, _) => db.Baskets.SingleOrDefaultAsync(b => b.Id == basketId, Token));

        Assert.Null(found);
    }

    private static Task<(BasketId BasketId, long Version)> OpenAsync(OrdersApp app, string customer, int lines) =>
        app.InTenantAsync(TestTenants.Acme, async (db, _) =>
        {
            var basket = Basket.Open(customer);
            for (var i = 1; i <= lines; i++)
                basket.Add($"Product {i}", i);
            (await db.SaveAggregateAsync(basket, Token)).AssertSuccess();
            return (basket.Id, basket.Version);
        });

    private static Task<(Result<ConcurrencyConflictError> Result, long Version)> ChangeAsync(
        OrdersApp app, BasketId basketId, Action<Basket> change, string userId = "user-42") =>
        app.InTenantAsync(TestTenants.Acme, async (db, _) =>
        {
            var basket = await db.Baskets.SingleAsync(b => b.Id == basketId, Token);
            change(basket);
            return (await db.SaveAggregateAsync(basket, Token), basket.Version);
        }, userId);

    private Task<T> RootAsync<T>(string column, BasketId basketId) =>
        database.ScalarAsync<T>($"SELECT {column} FROM orders.Baskets WHERE Id = @id", ("@id", basketId.Value));

    private Task<int> LinesAsync(string where, BasketId basketId) =>
        database.ScalarAsync<int>(
            $"SELECT COUNT(*) FROM orders.BasketLines WHERE BasketId = @id AND {where}",
            ("@id", basketId.Value),
            ("@opened", Opened));
}
