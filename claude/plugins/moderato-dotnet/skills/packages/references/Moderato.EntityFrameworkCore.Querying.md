# Moderato.EntityFrameworkCore.Querying

Read store helpers: optional filters (`WhereIf`), the order the user chose (`OrderBy`) and one page with a projection (`ToPagedResultAsync`) on `PageRequest`/`PagedResult<T>`.

## Install
1. `<PackageReference Include="Moderato.EntityFrameworkCore.Querying" />` (or via `Moderato.Layer.Infrastructure.EfCore`)
2. No registration.

## Use
<!-- snippet: read-store -->
```csharp
// Banking.Infrastructure.Database/Accounts/CustomerAccountsReadStore.cs — optional filters with WhereIf, the user's sort; counted, paged and projected in SQL.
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
```

|Member|Meaning|
|-|-|
|`WhereIf(isApplied, predicate)`|`Where(predicate)` when `isApplied`, else the query unchanged: no SQL for a filter not given|
|`OrderBy(keySelector, direction)`|`OrderBy` or `OrderByDescending` by `SortDirection`; then `ThenBy` a unique key|
|`ToPagedResultAsync(request, projection, ct)`|On an ordered query: `LongCountAsync`, then `Skip`/`Take`/`Select(projection)`; `PagedResult.Create(items, request, total)`|

## Behaviour
- Ordered input only (`IOrderedQueryable<T>`): a page without a stable order repeats or skips rows; end with a unique key (`ThenBy(r => r.Id)`).
- Two queries: the count, then the page. A page past the last one (also `int.MaxValue`) is empty with correct metadata, without the second query.
- The projection runs in SQL; map to the contract item there, not after `ToListAsync`.
- Analyzer MOD0402 reports `Queryable.Skip` in a member returning `PagedResult<T>`.

## Configure
|Setting|Default|Meaning|
|-|-|-|
|—|—|No options|

## Rules
- [Data access: read stores](../../dotnet-backend/references/data-access.md) · [Moderato.Contracts](Moderato.Contracts.md) (`PageRequest`, `PagedResult<T>`)
- [Example: infrastructure](../../dotnet-backend/references/example-infrastructure.md)
