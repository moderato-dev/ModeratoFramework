using Catalog.Domain.Shared;
using FluentMigrator;
using Moderato.Migrations;

namespace Catalog.Database.Migrations.Migrations;

[Migration(2026_01_01_0001, "catalog: outbox, inbox, idempotency")]
public sealed class M_20260101_0001_CreateCatalogTables : Migration
{
    private const string SchemaName = CatalogNames.Module;

    public override void Up()
    {
        // The schema itself is created with the module's history table (ModuleVersionTable owns it).
        Execute.Sql(OutboxTableScripts.CreateV1(SchemaName));
        Execute.Sql(IdempotencyTableScripts.CreateV1(SchemaName));
    }

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
