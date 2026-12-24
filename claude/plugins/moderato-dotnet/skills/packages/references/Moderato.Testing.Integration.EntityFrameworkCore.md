# Moderato.Testing.Integration.EntityFrameworkCore

The schema-vs-model test (ADR-0005) for a module with a DbContext: the migrations own the schema and the DbContext only maps it, so drift fails one test instead of the first query that touches it. Its own package: `Moderato.Testing.Integration` stays free of EF Core (fake OIDC, hosts without a DbContext). SQL Server.

## Install
1. `<PackageReference Include="Moderato.Testing.Integration.EntityFrameworkCore" />` in `<M>.IntegrationTests` (or via `Moderato.Layer.Testing`).
2. One test per DbContext, on the database the module's own migrations (`MigrateUp`) migrated (the module fixture).

## Use
<!-- snippet: schema-matches-model -->
```csharp
// Banking.IntegrationTests/MatchingTheSchemaToTheModel.cs — one test per DbContext, on the database the module's own migrations (MigrateUp) migrated.
[Trait("Category", "slow")]
public sealed class MatchingTheSchemaToTheModel(
    BankingApi api
) : IClassFixture<BankingApi>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_BankingDbContext_model() =>
        await SchemaAssert.MatchesModelAsync<BankingDbContext>(api.Services);
}
```

|Checked (model → database)|Failure line|
|-|-|
|Every mapped table|`table banking.Accounts is missing`|
|Every mapped column: store type (a model type without length/precision accepts the database's), nullability, identity (the model generates the value as identity, or sets it itself)|`column banking.Accounts.Name: model nvarchar(100), database nvarchar(50)`|
|Primary key, unique indexes and alternate keys (same columns, in order)|`primary key of banking.Accounts: model (Id), database (Number)`|
|Sequences: type and increment|`sequence banking.OutboxMessageSequence: model bigint increment 100, database bigint increment 1`|
|NOT NULL columns the model does not map have a default (identity, computed, rowversion, default constraint)|`column banking.Accounts.Iban is NOT NULL without a default and not in the model: inserts through the model fail`|

`SchemaAssert.EveryStringColumnHasALength<TDbContext>(services)` reads the model only (a placeholder connection string is enough): fails on every text column that is `nvarchar(max)`/`varchar(max)` without `HasColumnType`, also enums, value objects and primitive collections stored as text; not the column of a `ToJson()` mapping. Belongs in the convention tests ([convention-tests.md](../../dotnet-testing/references/convention-tests.md)).

`UnitAssert.EveryEntityDeclaresItsUnit<TDbContext>(services)` reads the model only: fails on every entity without `IsOwnedBy<TUnit>()`, `IsSharedAcrossUnits()` or `IsUnit()`; owned types and the framework's own rows (outbox, idempotency) are left out; an app without `AddModeratoUnits()` passes ([units.md](../../dotnet-backend/references/units.md)).

Names compare case-insensitively. Unmapped tables (`VersionInfo`) and unmapped nullable columns (an expand step ahead of the code) pass. The failure lists every difference.

## Rules
- Not checked: non-unique indexes, foreign keys, check constraints, default values (only that one exists), collations, index filters and included columns, computed expressions, views. Queries that depend on them show it in the module's integration tests.
- [data-access.md](../../dotnet-backend/references/data-access.md#migrations-adr-0005-fluentmigrator-per-module)
