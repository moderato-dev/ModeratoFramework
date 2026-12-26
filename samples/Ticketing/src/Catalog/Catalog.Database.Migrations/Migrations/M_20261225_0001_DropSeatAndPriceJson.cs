using Catalog.Domain.Shared;
using FluentMigrator;

namespace Catalog.Database.Migrations.Migrations;

[Migration(2026_12_25_0001, "catalog: drop the JSON columns the child tables replaced")]
public sealed class M_20261225_0001_DropSeatAndPriceJson : Migration
{
    private const string SchemaName = CatalogNames.Schema;

    public override void Up()
    {
        Delete.Column("Layout").FromTable("Halls").InSchema(SchemaName);
        Delete.Column("Prices").FromTable("Performances").InSchema(SchemaName);
    }

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
