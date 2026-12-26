using Banking.Domain.Shared;
using Banking.Domain.Shared.Customers;
using FluentMigrator;
using Moderato.Contracts;
using Moderato.Migrations;

namespace Banking.Database.Migrations.Migrations;

// <snippet:create-banking-tables>
// FluentMigrator; framework tables from their frozen V1 scripts.
[Migration(2026_03_01_0001, "banking: customers, accounts, outbox, inbox, idempotency")]
public sealed class M_20260301_0001_CreateBankingTables : Migration
{
    private const string SchemaName = BankingNames.Schema;

    public override void Up()
    {
        // The schema itself is created with the module's history table (ModuleVersionTable owns it).
        // <snippet-hide> Customers: the same shape
        Create.Table("Customers").InSchema(SchemaName)
            .WithColumn("Id").AsInt64().NotNullable().PrimaryKey("PK_Customers").Identity()
            .WithColumn("TenantId").AsGuid().NotNullable()
            .WithColumn("Name").AsString(StringLengths.Name).NotNullable()
            .WithColumn("OnlineBankingUserId").AsString(CustomerConstants.OnlineBankingUserIdMaxLength).Nullable()
            .WithColumn("IsBlocked").AsBoolean().NotNullable()
            .WithColumn("PrimaryAccountId").AsGuid().Nullable()
            .WithColumn("PrimaryAccountOpenedAt").AsDateTimeOffset().Nullable()
            .WithColumn("Version").AsInt64().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();
        Create.Index("IX_Customers_TenantId_Name").OnTable("Customers").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("Name").Ascending();
        // </snippet-hide>

        Create.Table("Accounts").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Accounts")
            .WithColumn("TenantId").AsGuid().NotNullable()
            .WithColumn("CustomerId").AsInt64().NotNullable()
                .ForeignKey("FK_Accounts_Customers", SchemaName, "Customers", "Id")
            // <snippet-hide> Name, Balance, WithdrawalLimit, OpenedAt, IsClosed, IsWelcomeBonusPaid
            .WithColumn("Name").AsString(StringLengths.Name).NotNullable()
            .WithColumn("Balance").AsDecimal(19, 2).NotNullable()
            .WithColumn("WithdrawalLimit").AsDecimal(19, 2).NotNullable()
            .WithColumn("OpenedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("IsClosed").AsBoolean().NotNullable()
            .WithColumn("IsWelcomeBonusPaid").AsBoolean().NotNullable()
            // </snippet-hide>
            .WithColumn("Version").AsInt64().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();
        Create.Index("IX_Accounts_TenantId_CustomerId").OnTable("Accounts").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("CustomerId").Ascending();

        Execute.Sql(OutboxTableScripts.CreateV1(SchemaName));
        Execute.Sql(IdempotencyTableScripts.CreateV2(SchemaName));
    }

    public override void Down() => throw new NotSupportedException("Forward only: restore a backup instead.");
}
// </snippet:create-banking-tables>
