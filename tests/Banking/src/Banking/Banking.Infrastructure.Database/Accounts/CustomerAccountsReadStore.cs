using Banking.Application.Accounts.CustomerAccounts;
using Banking.Application.Contracts.Accounts;
using Banking.Domain.Shared.Customers;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;

namespace Banking.Infrastructure.Database.Accounts;

/// <summary>A customer's accounts as one paged query (tenant filter included).</summary>
public sealed class CustomerAccountsReadStore(BankingDbContext db) : ICustomerAccountsReadStore
{
    // <snippet:read-store>
    // optional filters with WhereIf; ordered, counted, paged and projected in SQL.
    /// <inheritdoc />
    public async Task<PagedResult<AccountListItem>?> GetAsync(CustomerId customerId, CustomerAccountsQuery query, CancellationToken cancellationToken)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == customerId, cancellationToken))
            return null;

        return await db.Accounts.AsNoTracking()
            .Where(a => a.CustomerId == customerId)
            .WhereIf(!query.IsClosedIncluded, a => !a.IsClosed)
            .OrderBy(a => a.OpenedAt).ThenBy(a => a.Id)
            .ToPagedResultAsync(query, a => new AccountListItem { AccountId = a.Id, Name = a.Name.Value, Balance = a.Balance, IsClosed = a.IsClosed }, cancellationToken);
    }
    // </snippet:read-store>
}
