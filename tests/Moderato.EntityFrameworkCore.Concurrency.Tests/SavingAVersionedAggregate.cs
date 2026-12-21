using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Concurrency.Tests.Fixtures;
using Moderato.Results;
using Moderato.Testing;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests;

/// <summary>
/// Optimistic concurrency per aggregate: an incremented <c>bigint</c> on the root row, checked against the version the
/// aggregate was loaded with. A conflict is a <see cref="ConcurrencyConflictError"/> (409), never an exception.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class SavingAVersionedAggregate(
    CrmDatabase database
) : IClassFixture<CrmDatabase>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private async Task<long> AddCustomerAsync(string name)
    {
        await using var db = database.CreateContext();
        return (await new CustomerRepository(db).AddAsync(new Customer(name), Cancellation)).AssertSuccess();
    }

    private async Task<Customer?> FindAsync(long customerId)
    {
        await using var db = database.CreateContext();
        return await new CustomerRepository(db).GetAsync(customerId, Cancellation);
    }

    private async Task<Customer> GetAsync(long customerId) =>
        await FindAsync(customerId) ?? throw new InvalidOperationException("Not found.");

    private async Task<Result<ConcurrencyConflictError>> SaveAsync(Customer customer)
    {
        await using var db = database.CreateContext();
        return await new CustomerRepository(db).SaveAsync(customer, Cancellation);
    }

    [Fact]
    public async Task Stores_a_new_aggregate_as_version_1()
    {
        var customer = new Customer("Ada");
        await using var db = database.CreateContext();

        var customerId = (await new CustomerRepository(db).AddAsync(customer, Cancellation)).AssertSuccess();

        Assert.Equal(1, customer.Version);
        Assert.Equal(1, (await GetAsync(customerId)).Version);
    }

    [Fact]
    public async Task Increments_the_version_on_every_save_and_hands_it_to_the_aggregate()
    {
        var customer = await GetAsync(await AddCustomerAsync("Ada"));

        customer.Rename("Ada Lovelace");
        (await SaveAsync(customer)).AssertSuccess();
        Assert.Equal(2, customer.Version);

        customer.Rename("Countess of Lovelace");
        (await SaveAsync(customer)).AssertSuccess();

        Assert.Equal(3, customer.Version);
        Assert.Equal(3, (await GetAsync(customer.Id)).Version);
    }

    [Fact]
    public async Task Increments_the_version_when_only_a_child_row_changed()
    {
        var customer = await GetAsync(await AddCustomerAsync("Grace"));

        customer.AddAddress("Navy Yard 1");
        (await SaveAsync(customer)).AssertSuccess();

        var stored = await GetAsync(customer.Id);
        Assert.Equal(2, stored.Version);
        Assert.Equal(["Navy Yard 1"], stored.Addresses);
    }

    [Fact]
    public async Task Gives_the_second_of_two_concurrent_saves_a_conflict()
    {
        var customerId = await AddCustomerAsync("Alan");
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var firstRow = await first.Customers.SingleAsync(c => c.Id == customerId, Cancellation);
        var secondRow = await second.Customers.SingleAsync(c => c.Id == customerId, Cancellation);
        var firstCustomer = firstRow.ToDomain();
        var secondCustomer = secondRow.ToDomain();

        firstRow.Name = "Alan Turing";
        (await first.SaveAggregateAsync(firstRow, firstCustomer, Cancellation)).AssertSuccess();
        secondRow.Name = "A. M. Turing";
        var saved = await second.SaveAggregateAsync(secondRow, secondCustomer, Cancellation);

        saved.AssertFailure().Is<ConcurrencyConflictError>();
        var stored = await GetAsync(customerId);
        Assert.Equal(("Alan Turing", 2L), (stored.Name, stored.Version));
        Assert.Equal(1, secondCustomer.Version);
    }

    [Fact]
    public async Task Gives_a_stale_aggregate_a_conflict_although_the_repository_reloads_the_row()
    {
        var customerId = await AddCustomerAsync("Linus");
        var stale = await GetAsync(customerId);
        var fresh = await GetAsync(customerId);
        fresh.Rename("Linus Torvalds");
        (await SaveAsync(fresh)).AssertSuccess();

        stale.AddAddress("Helsinki 1");
        var saved = await SaveAsync(stale);

        saved.AssertFailure().Is<ConcurrencyConflictError>();
        Assert.Empty((await GetAsync(customerId)).Addresses);
    }

    [Fact]
    public async Task Gives_a_delete_after_a_concurrent_update_a_conflict()
    {
        var customerId = await AddCustomerAsync("Barbara");
        var stale = await GetAsync(customerId);
        var fresh = await GetAsync(customerId);
        fresh.Rename("Barbara Liskov");
        (await SaveAsync(fresh)).AssertSuccess();

        await using var db = database.CreateContext();
        var deleted = await new CustomerRepository(db).DeleteAsync(stale, Cancellation);

        deleted.AssertFailure().Is<ConcurrencyConflictError>();
        Assert.Equal("Barbara Liskov", (await GetAsync(customerId)).Name);
    }

    [Fact]
    public async Task Gives_an_update_after_a_concurrent_delete_a_conflict()
    {
        var customerId = await AddCustomerAsync("Edsger");
        await using var updater = database.CreateContext();
        var row = await updater.Customers.SingleAsync(c => c.Id == customerId, Cancellation);
        var customer = row.ToDomain();
        await using (var deleter = database.CreateContext())
        {
            (await new CustomerRepository(deleter).DeleteAsync(
                await GetAsync(customerId),
                Cancellation)).AssertSuccess();
        }

        row.Name = "Edsger Dijkstra";
        var saved = await updater.SaveAggregateAsync(row, customer, Cancellation);

        saved.AssertFailure().Is<ConcurrencyConflictError>();
        Assert.Null(await FindAsync(customerId));
    }

    [Fact]
    public async Task Deletes_an_aggregate_loaded_with_the_current_version()
    {
        var customer = await GetAsync(await AddCustomerAsync("Frances"));
        await using var db = database.CreateContext();

        (await new CustomerRepository(db).DeleteAsync(customer, Cancellation)).AssertSuccess();

        Assert.Null(await FindAsync(customer.Id));
    }
}
