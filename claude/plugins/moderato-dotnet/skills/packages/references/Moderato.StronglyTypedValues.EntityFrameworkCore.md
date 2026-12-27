# Moderato.StronglyTypedValues.EntityFrameworkCore

EF Core value converters for every strongly typed value of the registered catalogs: no code per ID, no reflection. `int`/`long` ID keys become identity columns.

## Install
1. `<PackageReference Include="Moderato.StronglyTypedValues.EntityFrameworkCore" />` (or via `Moderato.Layer.Infrastructure.EfCore`)
2. Module `Install`: `services.AddStronglyTypedValues(BankingStronglyTypedValues.Catalog)` ([Moderato.StronglyTypedValues](Moderato.StronglyTypedValues.md)). The DbContext takes `IEnumerable<IStronglyTypedValueCatalog>` and calls `UseStronglyTypedValues` in `ConfigureConventions`.

## Use
```csharp
public sealed class ShopDbContext(
    DbContextOptions<ShopDbContext> options,
    IEnumerable<IStronglyTypedValueCatalog> catalogs
) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.UseStronglyTypedValues(catalogs);
}

public sealed class Customer : AggregateRoot      // mapped directly (ADR-0050)
{
    public CustomerId Id { get; private set; }     // [StronglyTypedId] record struct (long): bigint identity
    public BranchId? HomeBranch { get; private set; }   // nullable ID: nullable int
    public CustomerName Name { get; private set; } // [ValueObject<string>]: nvarchar
    public List<OrderId> Orders { get; private set; } = [];   // PrimitiveCollection(...): JSON array of Guids, no ElementType config
}

// Typed IDs in LINQ translate to SQL parameters of the underlying type
var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == customerId, cancellationToken);
var some = await db.Customers.Where(c => wanted.Contains(c.Id)).ToListAsync(cancellationToken);   // [Id] IN (...)

db.Customers.Add(customer);
await db.SaveChangesAsync(cancellationToken);
var id = customer.Id;                              // identity value, read back by SaveChanges

// A value object's underlying value in a query: cast through object (EF Core emits CAST; not sargable: search only)
var found = db.Customers.Where(c => ((string)(object)c.Name).Contains(search));
```

## Mapping
|ID value|Column (SQL Server)|Primary key (single property, not a foreign key)|
|-|-|-|
|`long`|`bigint`|Identity (generated on add)|
|`int`|`int`|Identity|
|`Guid`|`uniqueidentifier`|Assigned by the domain (`AccountId.New(time)`; `GuidKind.SqlServerSequential` keeps a clustered key in insert order), never generated|
|`string`|`nvarchar(max)`; key/index `nvarchar(450)`|Assigned by the domain; set `HasMaxLength` per row|
|Any, with `Owner`|As its value type|Never generated, also `int`/`long` (assigned elsewhere, ADR-0043)|
|Value object|As its value type (`decimal`, `date`, …)|Read back with `From` (no validation: stored data was valid when written; a rule change is a data migration)|

A `decimal` value object maps to `decimal(18,2)` with an EF Core warning unless you set precision: `configurationBuilder.Properties<Price>().HavePrecision(18, 2)` in `ConfigureConventions`, next to `UseStronglyTypedValues` (or `HasPrecision` per property).

LINQ over a converted member's `Value` (`c.Email.Value.StartsWith(…)`) does not translate: compare whole values (`c.Email == email`) or map a separate column.

- `StronglyTypedValueConverter<TSelf, TValue>`: `x.Value` ↔ `TSelf.From(value)` (no validation) (through a generic helper: expression trees cannot call static abstract members).
- `UseStronglyTypedValues` registers per ID `Properties<TId>().HaveConversion(...)` (properties, keys, foreign keys, `TId?`), `DefaultTypeMapping<TId>()` (query parameters, `FromSql`) and a convention for the elements of a primitive collection (`List<TId>`; `Properties<T>` does not reach elements).
- A primitive collection is a list or an array: EF Core refuses a `HashSet<T>`, and maps no `IReadOnlyCollection<T>`. The domain keeps a private `List<OrderId> _orders` behind its read-only property: `Ignore` the property and map the field, `PrimitiveCollection<List<OrderId>>("_orders").HasColumnName("Orders")`.
- Explicit configuration wins: `Property(r => r.Id).ValueGeneratedNever()` keeps an `int`/`long` key out of identity; `ElementType(e => e.HasConversion(...))` replaces the element converter.
- The model is cached per DbContext type: the catalogs of the first instance count. Catalogs are app-wide singletons, so that is all of them.

## Behaviour
|Case|Result|
|-|-|
|`UseStronglyTypedValues(null)`|`ArgumentNullException` when the model is built|
|ID whose catalog is not registered|`InvalidOperationException` when the model is built (EF Core cannot map the property)|

## Configure
|Setting|Default|Meaning|
|-|-|-|
|—|—|No options; the catalogs are the configuration|

## Rules
- [Domain modelling: IDs](../../dotnet-backend/references/domain-modelling.md) · [Data access: SQL Server conventions](../../dotnet-backend/references/data-access.md)
- [Example: repository](../../dotnet-backend/references/example-infrastructure.md)
- ADR-0012 (catalog + generic visitor per layer)
