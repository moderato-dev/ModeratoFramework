using FluentMigrator;
using Moderato.Contracts;
using Payments.Domain.Shared;
using Payments.Domain.Shared.Payments;

namespace Payments.Database.Migrations;

/// <summary>
/// Payments: one per order (unique per tenant), tenant column first in every index, audit columns,
/// application-incremented version.
/// </summary>
[Migration(2026_12_11_0002, "payments: payments")]
public sealed class CreatePayments : Migration
{
    private const string SchemaName = PaymentsNames.Schema;

    /// <inheritdoc />
    public override void Up()
    {
        Create.Table("Payments").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Payments")
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("OrderId").AsGuid().NotNullable()
            .WithColumn("CustomerId").AsString(PaymentConstants.CustomerIdMaxLength).NotNullable()
            .WithColumn("AmountInCents").AsInt32().NotNullable()
            .WithColumn("Currency").AsAnsiString(PaymentConstants.CurrencyLength).NotNullable()
            .WithColumn("State").AsAnsiString(20).NotNullable()
            .WithColumn("StartedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ProviderReference").AsAnsiString(PaymentConstants.ProviderReferenceMaxLength).Nullable()
            .WithColumn("RedirectUrl").AsAnsiString(StringLengths.Url).Nullable()
            .WithColumn("FailureReason").AsString(PaymentConstants.ReasonMaxLength).Nullable()
            .WithColumn("CompletedAt").AsDateTimeOffset().Nullable()
            .WithColumn("IsRefundRequested").AsBoolean().NotNullable()
            .WithColumn("RefundReason").AsString(PaymentConstants.ReasonMaxLength).Nullable()
            .WithColumn("RefundReference").AsAnsiString(PaymentConstants.ProviderReferenceMaxLength).Nullable()
            .WithColumn("RefundedAt").AsDateTimeOffset().Nullable()
            .WithColumn("ProviderEvents").AsString(int.MaxValue).NotNullable()
            .WithColumn("Version").AsInt64().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();
        Create.Index("UX_Payments_TenantId_OrderId").OnTable("Payments").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("OrderId").Ascending().WithOptions().Unique();
        Create.Index("IX_Payments_TenantId_StartedAt").OnTable("Payments").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("StartedAt").Descending();
        Create.Index("IX_Payments_TenantId_State_StartedAt").OnTable("Payments").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("State").Ascending().OnColumn("StartedAt").Descending();
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
