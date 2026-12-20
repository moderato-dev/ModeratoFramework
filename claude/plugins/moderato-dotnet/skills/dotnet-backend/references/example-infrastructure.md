# Example: repository, DbContext, registration, migration
Source: `tests/Banking/src/Banking/Banking.Infrastructure.Database` and `Banking.Database.Migrations`. Contents: repository · DbContext · registration · migration. Module wiring: [example-module.md](example-module.md).

<!-- snippet: account-repository -->
```csharp
// Banking.Infrastructure.Database/Accounts/AccountRepository.cs — the storage row (AccountRow, internal) is separate from the aggregate; schema "banking", PascalCase tables and columns.
public sealed class AccountRepository(
    BankingDbContext db, [FromKeyedServices(BankingNames.Module)] IOutbox outbox, IDomainEventDispatcher dispatcher) : IAccountRepository
{
    public async Task<Account?> GetAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        var row = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == accountId, cancellationToken);
        return row?.ToDomain();
    }

    // … CountOpenAsync

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken)
    {
        var row = await db.Accounts.SingleOrDefaultAsync(a => a.Id == account.Id, cancellationToken);
        if (row is null)
        {
            if (account.Version != 0) return new ConcurrencyConflictError();   // deleted since it was loaded
            row = new AccountRow { Id = account.Id };
            db.Accounts.Add(row);
        }

        row.ApplyFrom(account);
        await dispatcher.DispatchAsync(account.DequeueEvents(), outbox, cancellationToken);   // stages integration events
        return await db.SaveAggregateAsync(row, account, cancellationToken);                  // one SaveChanges, version-guarded
    }
}
```

<!-- snippet: banking-db-context -->
```csharp
// Banking.Infrastructure.Database/BankingDbContext.cs
public sealed class BankingDbContext(DbContextOptions<BankingDbContext> options, ITenantContext tenantContext, IEnumerable<IStronglyTypedValueCatalog> idCatalogs)
    : DbContext(options), ITenantIsolatedDbContext
{
    // … DbSets

    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.UseStronglyTypedValues(idCatalogs);
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(BankingNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        // … CustomerRow: the same shape
        modelBuilder.Entity<AccountRow>(account =>
        {
            account.ToTable("Accounts");
            account.Property(a => a.Name).HasMaxLength(StringLengths.Name);
            account.Property(a => a.Balance).HasPrecision(19, 2);
            account.Property(a => a.WithdrawalLimit).HasPrecision(19, 2);
            account.HasIndex(a => a.CustomerId);
            account.HasVersion(a => a.Version); // application-incremented bigint
            account.IsTenantOwned();            // TenantId column, query filter, save guard
            account.HasAuditColumns();
        });
    }
}
```

<!-- snippet: read-store -->
```csharp
// Banking.Infrastructure.Database/Accounts/CustomerAccountsReadStore.cs — optional filters with WhereIf; ordered, counted, paged and projected in SQL.
public async Task<PagedResult<AccountListItem>?> GetAsync(CustomerId customerId, CustomerAccountsQuery query, CancellationToken cancellationToken)
{
    if (!await db.Customers.AnyAsync(c => c.Id == customerId, cancellationToken))
        return null;

    return await db.Accounts.AsNoTracking()
        .Where(a => a.CustomerId == customerId)
        .WhereIf(!query.IsClosedIncluded, a => !a.IsClosed)
        .OrderBy(a => a.OpenedAt).ThenBy(a => a.Id)
        .ToPagedResultAsync(query, a => new AccountListItem { AccountId = a.Id, Name = a.Name, Balance = a.Balance, IsClosed = a.IsClosed }, cancellationToken);
}
```

<!-- snippet: add-banking-database use-banking-database -->
```csharp
// Banking.Infrastructure.Database/BankingDatabaseServiceCollectionExtensions.cs
public static IServiceCollection AddBankingDatabase(this IServiceCollection services, IConfiguration configuration)
{
    ArgumentNullException.ThrowIfNull(configuration);

    // Read when the first DbContext is built, not now: build-time OpenAPI generation runs Program without connection strings.
    services.AddDbContext<BankingDbContext>(options => options
        .UseSqlServer(configuration.GetConnectionString(BankingNames.ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{BankingNames.ConnectionStringName}' is missing."))
        .UseTenantIsolation());
    services.AddScoped<ICustomerRepository, CustomerRepository>();
    services.AddScoped<IAccountRepository, AccountRepository>();
    services.AddScoped<IEligibleCustomersReadStore, EligibleCustomersReadStore>();
    services.AddScoped<ICustomerAccountsReadStore, CustomerAccountsReadStore>();
    services.AddEntityFrameworkIdempotency<BankingDbContext>(BankingNames.Module);
    return services;
}

// Banking.Infrastructure.Database/BankingMessagingBuilderExtensions.cs — outbox/inbox + auditing of the aggregate rows.
public static ModuleMessagingBuilder UseBankingDatabase(this ModuleMessagingBuilder messaging) => messaging
    .UseEntityFrameworkOutbox<BankingDbContext>()
    .UseEntityFrameworkAuditing<BankingDbContext>(audit => audit
        .Entity<CustomerRow>("customer", row => row.Id)
        .Entity<AccountRow>("account", row => row.Id));
```

<!-- snippet: create-banking-tables -->
```csharp
// Banking.Database.Migrations/CreateBankingTables.cs — FluentMigrator; framework tables from their frozen V1 scripts.
[Migration(2026_03_01_0001, "banking: customers, accounts, outbox, inbox, idempotency")]
public sealed class CreateBankingTables : Migration
{
    private const string SchemaName = BankingNames.Schema;

    public override void Up()
    {
        // The schema itself is created with the module's history table (ModuleVersionTable owns it).
        // … Customers: the same shape

        Create.Table("Accounts").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Accounts")
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("CustomerId").AsInt64().NotNullable().ForeignKey("FK_Accounts_Customers", SchemaName, "Customers", "Id")
            // … Name, Balance, WithdrawalLimit, OpenedAt, IsClosed, IsWelcomeBonusPaid
            .WithColumn("Version").AsInt64().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();
        Create.Index("IX_Accounts_TenantId_CustomerId").OnTable("Accounts").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("CustomerId").Ascending();

        Execute.Sql(OutboxTableScripts.CreateV1(SchemaName));
        Execute.Sql(IdempotencyTableScripts.CreateV1(SchemaName));
    }

    public override void Down() => throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
```
`BankingMigrations.MigrateUp(connectionString)` (`ModuleMigrations.MigrateUp` with the module's schema) runs it; `Banking.Migrator` calls it (generated `MigrateReferencedModules`, found by `[assembly: ModuleMigrationsAssembly]`) before the host starts, the integration tests through the same code (never at app start).
