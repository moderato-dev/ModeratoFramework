using Catalog.Domain.Shared;
using FluentMigrator;

namespace Catalog.Database.Migrations.Migrations;

[Migration(2026_12_25_0003, "catalog: venues (the unit type)")]
public sealed class M_20261225_0003_CreateVenues : Migration
{
    private const string SchemaName = CatalogNames.Schema;

    public override void Up()
    {
        Create.Table("Venues").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Venues")
            .WithColumn("TenantId").AsGuid().NotNullable().Indexed("IX_Venues_TenantId")
            .WithColumn("Slug").AsAnsiString(63).NotNullable()
            .WithColumn("Name").AsString(128).NotNullable()
            .WithColumn("ArchivedAt").AsDateTimeOffset().Nullable()
            .WithColumn("FormerSlugs").AsAnsiString(int.MaxValue).Nullable();
        Create.Index("IX_Venues_TenantId_Slug").OnTable("Venues").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("Slug").Ascending().WithOptions().Unique();
    }

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
