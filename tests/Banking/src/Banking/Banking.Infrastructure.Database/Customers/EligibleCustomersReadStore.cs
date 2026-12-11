using Banking.Application.Contracts.Customers;
using Banking.Application.Customers.EligibleCustomers;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;

namespace Banking.Infrastructure.Database.Customers;

/// <summary>The eligible-customer lookup as one filtered, paged query (tenant filter included).</summary>
public sealed class EligibleCustomersReadStore(BankingDbContext db) : IEligibleCustomersReadStore
{
    /// <inheritdoc />
    public async Task<PagedResult<CustomerLookupItem>> GetEligibleAsync(EligibleCustomersQuery query, int maximum, CancellationToken cancellationToken)
    {
        var eligible = db.Customers.AsNoTracking()
            .Where(c => !c.IsBlocked)
            .Select(c => new { c.Id, c.Name, OpenAccounts = db.Accounts.Count(a => a.CustomerId == c.Id && !a.IsClosed) })
            .Where(c => c.OpenAccounts < maximum);
        if (!string.IsNullOrWhiteSpace(query.Search))
            eligible = eligible.Where(c => c.Name.Contains(query.Search));

        var total = await eligible.LongCountAsync(cancellationToken);
        var page = await eligible.OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .ToListAsync(cancellationToken);
        var items = page.ConvertAll(c => new CustomerLookupItem { CustomerId = c.Id, Name = c.Name, OpenAccounts = c.OpenAccounts });
        return PagedResult.Create(items, query, total);
    }
}
