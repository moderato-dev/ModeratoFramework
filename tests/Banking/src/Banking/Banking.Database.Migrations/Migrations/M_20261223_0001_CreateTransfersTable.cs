using Banking.Domain.Shared;
using FluentMigrator;
using Moderato.Contracts;

namespace Banking.Database.Migrations.Migrations;

[Migration(2026_12_23_0001, "banking: transfers")]
public sealed class M_20261223_0001_CreateTransfersTable : Migration
{
    private const string SchemaName = BankingNames.Module;

    public override void Up() =>
        Create.Table("Transfers").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Transfers")
            .WithColumn("TenantId").AsGuid().NotNullable()
            .WithColumn("FromAccountId").AsGuid().NotNullable()
                .ForeignKey("FK_Transfers_FromAccounts", SchemaName, "Accounts", "Id")
            .WithColumn("ToAccountId").AsGuid().NotNullable()
                .ForeignKey("FK_Transfers_ToAccounts", SchemaName, "Accounts", "Id")
            .WithColumn("Amount").AsDecimal(19, 2).NotNullable()
            .WithColumn("Status").AsAnsiString(StringLengths.Code).NotNullable()
            .WithColumn("StartedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("Version").AsInt64().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();

    public override void Down() => throw new NotSupportedException("Forward only: restore a backup instead.");
}
