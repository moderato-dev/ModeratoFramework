using System.Data;
using Banking.Domain.Shared;
using FluentMigrator;

namespace Banking.Database.Migrations.Migrations;

[Migration(2026_12_24_0001, "banking: regions, branches and safe deposit boxes")]
public sealed class M_20261224_0001_CreateSafeDepositBoxesTable : Migration
{
    private const string SchemaName = BankingNames.Schema;

    // <snippet:unit-migration>
    public override void Up()
    {
        Create.Table("Regions").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Regions")
            .WithColumn("TenantId").AsGuid().NotNullable().Indexed("IX_Regions_TenantId")
            .WithColumn("Slug").AsAnsiString(63).NotNullable()
            .WithColumn("Name").AsString(128).NotNullable()
            .WithColumn("ArchivedAt").AsDateTimeOffset().Nullable()
            .WithColumn("FormerSlugs").AsAnsiString(int.MaxValue).Nullable();
        Create.Index("IX_Regions_TenantId_Slug").OnTable("Regions").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("Slug").Ascending().WithOptions().Unique();
        Create.Table("Branches").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Branches")
            .WithColumn("TenantId").AsGuid().NotNullable().Indexed("IX_Branches_TenantId")
            .WithColumn("ParentId").AsGuid().NotNullable()
                .ForeignKey("FK_Branches_Regions", SchemaName, "Regions", "Id")
            // <snippet-hide> Slug, Name, ArchivedAt, FormerSlugs: as Regions
            .WithColumn("Slug").AsAnsiString(63).NotNullable()
            .WithColumn("Name").AsString(128).NotNullable()
            .WithColumn("ArchivedAt").AsDateTimeOffset().Nullable()
            .WithColumn("FormerSlugs").AsAnsiString(int.MaxValue).Nullable();
        // </snippet-hide>
        Create.Index("IX_Branches_ParentId_Slug").OnTable("Branches").InSchema(SchemaName)
            .OnColumn("ParentId").Ascending().OnColumn("Slug").Ascending().WithOptions().Unique();
        Create.UniqueConstraint("AK_Branches_Id_ParentId").OnTable("Branches").WithSchema(SchemaName)
            .Columns("Id", "ParentId");
        Create.Table("SafeDepositBoxes").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_SafeDepositBoxes")
            .WithColumn("TenantId").AsGuid().NotNullable()
            .WithColumn("BranchId").AsGuid().NotNullable()
            .WithColumn("RegionId").AsGuid().NotNullable()
            // <snippet-hide> its own columns
            .WithColumn("CustomerId").AsInt64().NotNullable()
                .ForeignKey("FK_SafeDepositBoxes_Customers", SchemaName, "Customers", "Id")
            .WithColumn("Number").AsInt32().NotNullable()
            .WithColumn("Version").AsInt64().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();
        // </snippet-hide>
        // both units together; ON UPDATE CASCADE: a branch that moves to another region takes its rows along
        Create.ForeignKey("FK_SafeDepositBoxes_Branches")
            .FromTable("SafeDepositBoxes").InSchema(SchemaName).ForeignColumns("BranchId", "RegionId")
            .ToTable("Branches").InSchema(SchemaName).PrimaryColumns("Id", "ParentId")
            .OnUpdate(Rule.Cascade);
        // <snippet-hide> an index per stored unit: (TenantId, BranchId) and (TenantId, RegionId)
        Create.Index("IX_SafeDepositBoxes_TenantId_BranchId").OnTable("SafeDepositBoxes").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("BranchId").Ascending();
        Create.Index("IX_SafeDepositBoxes_TenantId_RegionId").OnTable("SafeDepositBoxes").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("RegionId").Ascending();
        // </snippet-hide>
    }
    // </snippet:unit-migration>

    public override void Down() => throw new NotSupportedException("Forward only: restore a backup instead.");
}
