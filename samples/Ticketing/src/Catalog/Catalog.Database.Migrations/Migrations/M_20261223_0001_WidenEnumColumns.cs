using Catalog.Domain.Shared;
using FluentMigrator;
using Moderato.Contracts;

namespace Catalog.Database.Migrations.Migrations;

[Migration(2026_12_23_0001, "catalog: enum columns with the shared code length")]
public sealed class M_20261223_0001_WidenEnumColumns : Migration
{
    private const string SchemaName = CatalogNames.Module;

    public override void Up()
    {
        Alter.Column("State").OnTable("Performances").InSchema(SchemaName)
            .AsAnsiString(StringLengths.Code).NotNullable();
        Alter.Column("TicketType").OnTable("PerformancePrices").InSchema(SchemaName)
            .AsAnsiString(StringLengths.Code).NotNullable();
    }

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
