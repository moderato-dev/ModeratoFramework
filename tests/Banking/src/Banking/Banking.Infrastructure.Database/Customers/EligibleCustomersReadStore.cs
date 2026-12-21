using Banking.Application.Contracts.Customers;
using Banking.Application.Customers;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;

namespace Banking.Infrastructure.Database.Customers;

/// <summary>The eligible-customer lookup as one filtered, paged query (tenant filter included).</summary>
public sealed class EligibleCustomersReadStore(
    BankingDbContext db
) : IEligibleCustomersReadStore
{
    /// <inheritdoc />
    public Task<PagedResult<CustomerLookupItem>> GetEligibleAsync(
        EligibleCustomersQuery query,
        int maximum,
        CancellationToken cancellationToken) =>
        db.Customers.AsNoTracking()
            .Where(c => !c.IsBlocked)
            .WhereIf(!string.IsNullOrWhiteSpace(query.Search), c => ((string)(object)c.Name).Contains(query.Search!))
            .Select(
                c => new { c.Id, c.Name, OpenAccounts = db.Accounts.Count(a => a.CustomerId == c.Id && !a.IsClosed) })
            .Where(c => c.OpenAccounts < maximum)
            .OrderBy(c => c.Name).ThenBy(c => c.Id)
            .ToPagedResultAsync(
                query,
                c => new CustomerLookupItem { CustomerId = c.Id, Name = c.Name.Value, OpenAccounts = c.OpenAccounts },
                cancellationToken);
}
