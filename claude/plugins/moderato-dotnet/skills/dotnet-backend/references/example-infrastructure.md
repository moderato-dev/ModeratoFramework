# Example: repository and module wiring

```csharp
// Banking.Infrastructure.Database/Accounts/CustomerAccountsRepository.cs
// Storage model (CustomerRow, AccountRow) is separate; schema "banking", PascalCase tables/columns.
internal sealed class CustomerAccountsRepository(BankingDbContext db, IOutbox outbox) : ICustomerAccountsRepository
{
    public async Task<CustomerAccounts?> GetAsync(CustomerId customerId, CancellationToken cancellationToken)
    {
        var row = await db.Customers.AsNoTracking().Include(c => c.Accounts)
            .SingleOrDefaultAsync(c => c.Id == customerId.Value, cancellationToken);
        return row?.ToDomain();
    }

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(CustomerAccounts customer, CancellationToken cancellationToken)
    {
        var row = await db.Customers.Include(c => c.Accounts)
            .SingleAsync(c => c.Id == customer.CustomerId.Value, cancellationToken);
        row.ApplyFrom(customer);
        db.Entry(row).Property(r => r.Version).OriginalValue = customer.Version;
        outbox.AddRange(customer.DequeueEvents());   // same transaction: events + audit records

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Result.Ok();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ConcurrencyConflictError();
        }
    }
}
```

```csharp
// Banking.Module/BankingModule.cs — explicit; host: builder.AddModule<BankingModule>()
public sealed class BankingModule : IModule, IModuleWithEndpoints
{
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddIds(BankingIds.Catalog);   // generated ID catalog, read by API and database
        services.AddScoped<OpenAccountHandler>();
        services.AddScoped<GetAccountHandler>();
        services.AddScoped<EligibleCustomersLookupHandler>();
        services.AddBankingDatabase(configuration);
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var banking = app.MapGroup("/banking").WithTags("Banking");
        OpenAccountEndpoint.Map(banking);
        GetAccountEndpoint.Map(banking);
        EligibleCustomersEndpoint.Map(banking);
    }
}
```
