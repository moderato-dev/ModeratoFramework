using Banking.Application.Accounts;
using Banking.Application.Contracts.Accounts.Queries;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Domain.Shared.Customers;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;

namespace Banking.Infrastructure.Database.Accounts;

public sealed class CustomerAccountsReadStore(
    BankingDbContext db
) : ICustomerAccountsReadStore
{
    // <snippet:read-store>
    // optional filters with WhereIf, the user's sort; counted, paged and projected in SQL.
    public async Task<PagedResult<AccountListItem>?> GetAsync(
        CustomerId customerId, CustomerAccountsQuery query, CancellationToken cancellationToken)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == customerId, cancellationToken))
            return null;

        var accounts = db.Accounts.AsNoTracking()
            .Where(a => a.CustomerId == customerId)
            .WhereIf(!query.IsClosedIncluded, a => !a.IsClosed);
        var sorted = query.Sort switch
        {
            AccountSort.Balance => accounts.OrderBy(a => a.Balance, query.Direction),
            _ => accounts.OrderBy(a => a.OpenedAt, query.Direction),
        };
        return await sorted.ThenBy(a => a.Id)
            .ToPagedResultAsync(query, AccountMappings.ToListItem, cancellationToken);
    }
    // </snippet:read-store>
}
