using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Moderato.EntityFrameworkCore.StronglyTypedValues.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.StronglyTypedValues.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class StoringIds(
    ShopDatabase database
) : IClassFixture<ShopDatabase>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reads_the_identity_key_back_after_saving()
    {
        await using var db = database.CreateContext();
        var first = new CustomerRow { Name = "Ada" };
        var second = new CustomerRow { Name = "Grace" };
        db.Customers.AddRange(first, second);

        await db.SaveChangesAsync(Cancellation);

        Assert.True(first.Id.Value > 0);
        Assert.Equal(first.Id.Value + 1, second.Id.Value);
    }

    [Fact]
    public async Task Generates_int_identity_keys_too()
    {
        await using var db = database.CreateContext();
        var branch = new BranchRow { Name = "Ghent" };
        db.Branches.Add(branch);

        await db.SaveChangesAsync(Cancellation);

        Assert.True(branch.Id.Value > 0);
    }

    [Fact]
    public async Task Stores_the_guid_key_the_domain_assigned()
    {
        var orderId = OrderId.New(new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero)));
        await using (var db = database.CreateContext())
        {
            db.Orders.Add(
                new OrderRow { Id = orderId, CustomerId = new CustomerId(7), Currency = new CurrencyCode("EUR") });
            await db.SaveChangesAsync(Cancellation);
        }

        await using var reader = database.CreateContext();
        var order = await reader.Orders.SingleAsync(o => o.Id == orderId, Cancellation);

        Assert.Equal(new CustomerId(7), order.CustomerId);
        Assert.Equal(new CurrencyCode("EUR"), order.Currency);
    }

    [Fact]
    public async Task Reads_a_primitive_collection_of_ids_back()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero));
        var order = new OrderRow
        {
            Id = OrderId.New(time),
            CustomerId = new CustomerId(7),
            Currency = new CurrencyCode("EUR")
        };
        time.Advance(TimeSpan.FromMilliseconds(1));
        order.ReplacedOrders.Add(OrderId.New(time));
        await using (var db = database.CreateContext())
        {
            db.Orders.Add(order);
            await db.SaveChangesAsync(Cancellation);
        }

        await using var reader = database.CreateContext();

        Assert.Equal(
            order.ReplacedOrders,
            (await reader.Orders.SingleAsync(o => o.Id == order.Id, Cancellation)).ReplacedOrders);
    }

    [Fact]
    public async Task SqlServerSequential_keys_come_back_in_creation_order_from_ORDER_BY()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));
        var created = new List<OrderId>();
        for (var i = 0; i < 50; i++)
        {
            created.Add(OrderId.New(time));
            time.Advance(TimeSpan.FromMilliseconds(1));
        }

        await using (var db = database.CreateContext())
        {
            // Inserted in reverse: the order can only come from SQL Server's uniqueidentifier comparison.
            db.Orders.AddRange(
                created.AsEnumerable().Reverse().Select(
                    id => new OrderRow
                    {
                        Id = id,
                        CustomerId = new CustomerId(7),
                        Currency = new CurrencyCode("EUR")
                    }));
            await db.SaveChangesAsync(Cancellation);
        }

        await using var reader = database.CreateContext();
        var ordered = await reader.Orders.Where(
            o => created.Contains(o.Id)).OrderBy(o => o.Id).Select(o => o.Id).ToListAsync(Cancellation);

        Assert.Equal(created, ordered);
    }

    [Fact]
    public async Task Stores_a_string_key()
    {
        await using (var db = database.CreateContext())
        {
            db.Currencies.Add(new CurrencyRow { Code = new CurrencyCode("BGN"), Name = "Lev" });
            await db.SaveChangesAsync(Cancellation);
        }

        await using var reader = database.CreateContext();

        Assert.Equal(
            "Lev",
            (await reader.Currencies.SingleAsync(c => c.Code == new CurrencyCode("BGN"), Cancellation)).Name);
    }

    [Fact]
    public async Task Stores_a_nullable_id_with_and_without_a_value()
    {
        CustomerRow withBranch = new() { Name = "Linus", HomeBranch = new BranchId(3) }, withoutBranch = new()
        {
            Name = "Barbara"
        };
        await using (var db = database.CreateContext())
        {
            db.Customers.AddRange(withBranch, withoutBranch);
            await db.SaveChangesAsync(Cancellation);
        }

        await using var reader = database.CreateContext();

        Assert.Equal(
            new BranchId(3),
            (await reader.Customers.SingleAsync(c => c.Id == withBranch.Id, Cancellation)).HomeBranch);
        Assert.Null((await reader.Customers.SingleAsync(c => c.Id == withoutBranch.Id, Cancellation)).HomeBranch);
        Assert.Contains(
            withoutBranch.Id,
            await reader.Customers.Where(c => c.HomeBranch == null).Select(c => c.Id).ToListAsync(Cancellation));
    }

    [Fact]
    public async Task Finds_rows_by_a_list_of_ids_with_contains()
    {
        CustomerRow ada = new() { Name = "Ada" }, alan = new() { Name = "Alan" }, other = new() { Name = "Other" };
        await using (var db = database.CreateContext())
        {
            db.Customers.AddRange(ada, alan, other);
            await db.SaveChangesAsync(Cancellation);
        }

        await using var reader = database.CreateContext();
        List<CustomerId> wanted = [ada.Id, alan.Id];

        var names = await reader.Customers.Where(
            c => wanted.Contains(c.Id)).OrderBy(c => c.Id).Select(c => c.Name).ToListAsync(Cancellation);

        Assert.Equal(["Ada", "Alan"], names);
    }

    [Fact]
    public async Task Orders_ids_by_their_underlying_value_in_sql()
    {
        CustomerRow before = new() { Name = "Before" }, after = new() { Name = "After" };
        await using (var db = database.CreateContext())
        {
            db.Customers.Add(before);
            await db.SaveChangesAsync(Cancellation);
            db.Customers.Add(after);
            await db.SaveChangesAsync(Cancellation);
        }

        await using var reader = database.CreateContext();

        Assert.Equal(
            after.Id,
            await reader.Customers.Where(
                c => c.Id == after.Id || c.Id == before.Id).OrderByDescending(c => c.Id).Select(
                c => c.Id).FirstAsync(Cancellation));
    }

    [Fact]
    public async Task Changes_and_reads_back_a_private_list_of_ids()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero));
        var order = new OrderRow
        {
            Id = OrderId.New(time),
            CustomerId = new CustomerId(7),
            Currency = new CurrencyCode("EUR")
        };
        var (first, second) = (new OrderId(Guid.NewGuid()), new OrderId(Guid.NewGuid()));
        order.Merge(first);
        await using (var db = database.CreateContext())
        {
            db.Orders.Add(order);
            await db.SaveChangesAsync(Cancellation);
        }

        await using (var db = database.CreateContext())
        {
            (await db.Orders.SingleAsync(o => o.Id == order.Id, Cancellation)).Merge(second);
            await db.SaveChangesAsync(Cancellation);
        }

        await using var reader = database.CreateContext();
        Assert.Equal(
            [first, second],
            (await reader.Orders.SingleAsync(o => o.Id == order.Id, Cancellation)).MergedOrders);
    }
}
