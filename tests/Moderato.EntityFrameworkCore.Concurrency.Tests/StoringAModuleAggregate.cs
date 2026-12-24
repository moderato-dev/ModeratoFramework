using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.EntityFrameworkCore.Concurrency.Tests.Example;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;
using Moderato.Testing;
using SqlServerTests = Moderato.EntityFrameworkCore.Concurrency.Tests.Fixtures.SqlServerTests;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests;

/// <summary>
/// The EF Core conventions together, as a module uses them (skill example): typed IDs, tenant isolation and the
/// aggregate version in one DbContext and repository.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class StoringAModuleAggregate(
    BankingDatabase database
) : IClassFixture<BankingDatabase>
{
    private static readonly TenantId Acme = TenantId.Parse(TestTenants.Acme, null);
    private static readonly FakeTimeProvider Time = new(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private async Task<CustomerId> AddCustomerAsync(TenantId tenantId)
    {
        await using var scope = database.CreateScope(tenantId);
        var db = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        var row = new CustomerRow();
        db.Customers.Add(row);
        (await db.SaveVersionedAsync(row, loadedVersion: 0, Cancellation)).AssertSuccess();
        return row.Id;
    }

    private async Task<CustomerAccounts?> GetAsync(TenantId tenantId, CustomerId customerId)
    {
        await using var scope = database.CreateScope(tenantId);
        return await scope.ServiceProvider.GetRequiredService<CustomerAccountsRepository>().GetAsync(
            customerId,
            Cancellation);
    }

    private async Task<Result<ConcurrencyConflictError>> SaveAsync(TenantId tenantId, CustomerAccounts customer)
    {
        await using var scope = database.CreateScope(tenantId);
        return await scope.ServiceProvider.GetRequiredService<CustomerAccountsRepository>().SaveAsync(
            customer,
            Cancellation);
    }

    [Fact]
    public async Task Saves_the_aggregate_with_its_child_rows_and_next_version()
    {
        var customer = (await GetAsync(Acme, await AddCustomerAsync(Acme)))!;
        var accountId = customer.OpenAccount("Savings", Time);

        (await SaveAsync(Acme, customer)).AssertSuccess();

        var stored = (await GetAsync(Acme, customer.CustomerId))!;
        Assert.Equal(2, stored.Version);
        Assert.Equal("Savings", stored.Accounts[accountId]);
    }

    [Fact]
    public async Task Gives_a_stale_aggregate_a_conflict()
    {
        var customerId = await AddCustomerAsync(Acme);
        var stale = (await GetAsync(Acme, customerId))!;
        var fresh = (await GetAsync(Acme, customerId))!;
        fresh.OpenAccount("Fresh", Time);
        (await SaveAsync(Acme, fresh)).AssertSuccess();

        stale.OpenAccount("Stale", Time);

        (await SaveAsync(Acme, stale)).AssertFailure().Is<ConcurrencyConflictError>();
    }

    [Fact]
    public async Task Does_not_find_the_aggregate_of_another_tenant()
    {
        var customerId = await AddCustomerAsync(Acme);

        Assert.Null(await GetAsync(TenantId.Parse(TestTenants.Globex, null), customerId));
    }
}
