# Example: repository, DbContext, migration, module wiring

Source: `tests/Banking/src/Banking/Banking.Infrastructure.Database`, `Banking.Module`, `Banking.Host`. Contents: repository · DbContext · registration · migration · module.

```csharp
// Banking.Infrastructure.Database/Accounts/AccountRepository.cs
// Storage row (AccountRow, internal) is separate from the aggregate; schema "banking", PascalCase tables and columns.
public sealed class AccountRepository(
    BankingDbContext db, [FromKeyedServices(BankingNames.Module)] IOutbox outbox, IDomainEventDispatcher dispatcher) : IAccountRepository
{
    public async Task<Account?> GetAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        var row = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == accountId, cancellationToken);
        return row?.ToDomain();
    }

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

```csharp
// Banking.Infrastructure.Database/BankingDbContext.cs (excerpt)
public sealed class BankingDbContext(DbContextOptions<BankingDbContext> options, ITenantContext tenantContext, IEnumerable<IIdCatalog> idCatalogs)
    : DbContext(options), ITenantIsolatedDbContext
{
    public TenantIsolation TenantIsolation { get; } = new(tenantContext);
    protected override void ConfigureConventions(ModelConfigurationBuilder b) => b.UseIds(idCatalogs);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(BankingNames.Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        modelBuilder.Entity<AccountRow>(account =>
        {
            account.ToTable("Accounts");
            account.Property(a => a.Name).HasMaxLength(AccountConstants.NameMaxLength);
            account.Property(a => a.Balance).HasPrecision(19, 2);
            account.HasVersion(a => a.Version);   // application-incremented bigint
            account.IsTenantOwned();              // TenantId column, query filter, save guard
            account.HasAuditColumns();
        });
    }
}
```

```csharp
// BankingDatabaseServiceCollectionExtensions.AddBankingDatabase — explicit, connection string read lazily
services.AddDbContext<BankingDbContext>(options => options
    .UseSqlServer(configuration.GetConnectionString(BankingNames.ConnectionStringName)
        ?? throw new InvalidOperationException($"Connection string '{BankingNames.ConnectionStringName}' is missing."))
    .UseTenantIsolation());
services.AddScoped<IAccountRepository, AccountRepository>();
services.AddEntityFrameworkIdempotency<BankingDbContext>(BankingNames.Module);   // one per module

// BankingMessagingBuilderExtensions.UseBankingDatabase — outbox/inbox + auditing of the aggregate rows
messaging.UseEntityFrameworkOutbox<BankingDbContext>()
    .UseEntityFrameworkAuditing<BankingDbContext>(audit => audit.Entity<AccountRow>("account", row => row.Id));
```

```csharp
// Migrations/CreateBankingTables.cs — FluentMigrator; framework tables from their frozen V1 scripts
[Migration(2026_03_01_0001, "banking: customers, accounts, outbox, inbox, idempotency")]
public sealed class CreateBankingTables : Migration
{
    public override void Up()
    {
        Create.Table("Accounts").InSchema(BankingNames.Schema)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Accounts")
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("Balance").AsDecimal(19, 2).NotNullable()
            .WithColumn("Version").AsInt64().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()   // + CreatedBy, ChangedAt, ChangedBy
            /* … */;
        Create.Index("IX_Accounts_TenantId_CustomerId").OnTable("Accounts").InSchema(BankingNames.Schema)
            .OnColumn("TenantId").Ascending().OnColumn("CustomerId").Ascending();
        Execute.Sql(OutboxTables.CreateScriptV1(BankingNames.Schema));
        Execute.Sql(IdempotencyTables.CreateScriptV1(BankingNames.Schema));
    }

    public override void Down() => throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
```
`BankingMigrations.MigrateUp(connectionString)` runs it; the host's `migrate` command calls it (never at app start).

```csharp
// Banking.Module/BankingModule.cs — explicit; host: builder.AddModule<BankingModule>()
public sealed class BankingModule : IModule, IModuleWithEndpoints
{
    public string Name => BankingNames.Module;

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddIds(BankingIds.Catalog);                 // generated ID catalog: routes, JSON, EF Core, messages
        services.AddPermissions(BankingPermissions.All);
        services.AddBankingPolicies();
        services.AddModeratoLocalization(l => l.AddResources(BankingMessages.Assembly, BankingMessages.GetParameters));
        services.AddAuditPolicy(Name, AuditLevel.Full, audit => audit
            .Entity("customer", AuditLevel.Full, customer => customer.ExcludeValue("name")));   // personal data out of the audit
        services.AddBankingDatabase(configuration);
        services.AddSanctionsScreening();                    // outbound integration adapter
        services.AddScoped<OpenAccountHandler>();            // … one per use case
        services.AddMessaging(Name, messaging => messaging /* messaging.md */);
        services.AddJobs(Name, jobs => jobs /* jobs.md */);
    }

    public void MapEndpoints(IEndpointRouteBuilder app) => app
        .Map<RegisterCustomerEndpoint>()
        .Map<OpenAccountEndpoint>();                         // … one per use case
}
```
