using Catalog.Domain.Shared;
using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Performances;
using FluentMigrator;

namespace Catalog.Infrastructure.Database.Migrations;

/// <summary>Halls and performances: tenant column first in every index, audit columns, application-incremented versions.</summary>
[Migration(2026_12_11_0001, "catalog: halls, performances")]
public sealed class CreateHallsAndPerformances : Migration
{
    private const string SchemaName = CatalogNames.Schema;

    /// <inheritdoc />
    public override void Up()
    {
        Create.Table("Halls").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Halls")
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("Name").AsString(HallConstants.NameMaxLength).NotNullable()
            .WithColumn("Capacity").AsInt32().NotNullable()
            .WithColumn("Layout").AsString(int.MaxValue).NotNullable()
            .WithColumn("Version").AsInt64().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();
        Create.Index("IX_Halls_TenantId_Name").OnTable("Halls").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("Name").Ascending();

        Create.Table("Performances").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Performances")
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("HallId").AsGuid().NotNullable().ForeignKey("FK_Performances_Halls", SchemaName, "Halls", "Id")
            .WithColumn("Title").AsString(PerformanceConstants.TitleMaxLength).NotNullable()
            .WithColumn("StartsAt").AsDateTimeOffset().NotNullable()
            .WithColumn("EndsAt").AsDateTimeOffset().NotNullable()
            .WithColumn("State").AsAnsiString(20).NotNullable()
            .WithColumn("Prices").AsString(int.MaxValue).NotNullable()
            .WithColumn("Version").AsInt64().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();
        Create.Index("IX_Performances_TenantId_HallId_StartsAt").OnTable("Performances").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("HallId").Ascending().OnColumn("StartsAt").Ascending();
        Create.Index("IX_Performances_TenantId_StartsAt").OnTable("Performances").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("StartsAt").Ascending();
        Create.Index("IX_Performances_TenantId_State_EndsAt").OnTable("Performances").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("State").Ascending().OnColumn("EndsAt").Ascending();
    }

    /// <inheritdoc />
    public override void Down() => throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
