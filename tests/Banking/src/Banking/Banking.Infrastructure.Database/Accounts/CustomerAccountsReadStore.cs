using Banking.Application.Accounts.CustomerAccounts;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Customers;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;

namespace Banking.Infrastructure.Database.Accounts;

/// <summary>A customer's accounts as one paged query (tenant filter included).</summary>
public sealed class CustomerAccountsReadStore(BankingDbContext db) : ICustomerAccountsReadStore
{
    /// <inheritdoc />
    public async Task<PagedResult<AccountListItem>?> GetAsync(CustomerId customerId, CustomerAccountsQuery query, CancellationToken cancellationToken)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == customerId, cancellationToken)) return null;

        var accounts = db.Accounts.AsNoTracking().Where(a => a.CustomerId == customerId);
        if (!query.IsClosedIncluded) accounts = accounts.Where(a => !a.IsClosed);

        var total = await accounts.LongCountAsync(cancellationToken);
        var page = await accounts.OrderBy(a => a.OpenedAt).ThenBy(a => a.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .ToListAsync(cancellationToken);
        var items = page.ConvertAll(a => new AccountListItem { AccountId = a.Id, Name = a.Name, Balance = a.Balance, IsClosed = a.IsClosed });
        return PagedResult.Create(items, query, total);
    }
}
