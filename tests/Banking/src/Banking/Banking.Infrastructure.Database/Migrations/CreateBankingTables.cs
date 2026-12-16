using Banking.Domain.Shared;
using Banking.Domain.Shared.Accounts;
using Banking.Domain.Shared.Customers;
using FluentMigrator;
using Moderato.EntityFrameworkCore.Idempotency;
using Moderato.EntityFrameworkCore.Outbox;

namespace Banking.Infrastructure.Database.Migrations;

// <snippet:create-banking-tables>
// FluentMigrator; framework tables from their frozen V1 scripts.
/// <summary>
/// Version 1 of the module's tables: customers and accounts (tenant column first in every index, audit columns), and the
/// framework's outbox, inbox and idempotency tables from their frozen V1 scripts. Never edit an applied migration: add one.
/// </summary>
[Migration(2026_03_01_0001, "banking: customers, accounts, outbox, inbox, idempotency")]
public sealed class CreateBankingTables : Migration
{
    private const string SchemaName = BankingNames.Schema;

    /// <inheritdoc />
    public override void Up()
    {
        // The schema itself is created with the version table (BankingVersionTable.OwnsSchema).
        // <snippet-hide> Customers: the same shape
        Create.Table("Customers").InSchema(SchemaName)
            .WithColumn("Id").AsInt64().NotNullable().PrimaryKey("PK_Customers").Identity()
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("Name").AsString(CustomerConstants.NameMaxLength).NotNullable()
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
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("CustomerId").AsInt64().NotNullable().ForeignKey("FK_Accounts_Customers", SchemaName, "Customers", "Id")
            // <snippet-hide> Name, Balance, WithdrawalLimit, OpenedAt, IsClosed, IsWelcomeBonusPaid
            .WithColumn("Name").AsString(AccountConstants.NameMaxLength).NotNullable()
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

        Execute.Sql(OutboxTables.CreateScriptV1(SchemaName));
        Execute.Sql(IdempotencyTables.CreateScriptV1(SchemaName));
    }

    /// <inheritdoc />
    public override void Down() => throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
// </snippet:create-banking-tables>
