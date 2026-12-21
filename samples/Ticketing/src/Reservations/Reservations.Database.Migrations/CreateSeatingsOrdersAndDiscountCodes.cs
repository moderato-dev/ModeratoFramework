using FluentMigrator;
using Moderato.Contracts;
using Reservations.Domain.Shared;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Database.Migrations;

/// <summary>
/// Seatings, orders and discount codes: tenant column first in every index, audit columns, application-incremented
/// versions.
/// </summary>
[Migration(2026_12_11_0002, "reservations: seatings, orders, discount codes")]
public sealed class CreateSeatingsOrdersAndDiscountCodes : Migration
{
    private const string SchemaName = ReservationsNames.Schema;

    /// <inheritdoc />
    public override void Up()
    {
        Create.Table("Seatings").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Seatings")
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("StartsAt").AsDateTimeOffset().NotNullable()
            .WithColumn("EndsAt").AsDateTimeOffset().NotNullable()
            .WithColumn("PriceLevel").AsAnsiString(20).NotNullable()
            .WithColumn("ClosedReason").AsAnsiString(20).Nullable()
            .WithColumn("SeatCount").AsInt32().NotNullable()
            .WithColumn("Seats").AsString(int.MaxValue).NotNullable()
            .WithColumn("Version").AsInt64().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();
        Create.Index("IX_Seatings_TenantId_ClosedReason_StartsAt").OnTable("Seatings").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("ClosedReason").Ascending().OnColumn("StartsAt").Ascending();

        Create.Table("Orders").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_Orders")
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("PerformanceId").AsGuid().NotNullable().ForeignKey(
                "FK_Orders_Seatings",
                SchemaName,
                "Seatings",
                "Id")
            .WithColumn("CustomerId").AsString(OrderConstants.CustomerIdMaxLength).NotNullable()
            .WithColumn("State").AsAnsiString(20).NotNullable()
            .WithColumn("PriceLevel").AsAnsiString(20).NotNullable()
            .WithColumn("PlacedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ExpiresAt").AsDateTimeOffset().NotNullable()
            .WithColumn("Lines").AsString(int.MaxValue).NotNullable()
            .WithColumn("TicketCount").AsInt32().NotNullable()
            .WithColumn("SubtotalInCents").AsInt32().NotNullable()
            .WithColumn("TotalInCents").AsInt32().NotNullable()
            .WithColumn("DiscountCodeId").AsGuid().Nullable()
            .WithColumn("DiscountCode").AsString(DiscountCodeConstants.CodeMaxLength).Nullable()
            .WithColumn("DiscountPercentage").AsInt32().Nullable()
            .WithColumn("BuyerEmail").AsString(StringLengths.Email).Nullable()
            .WithColumn("BuyerName").AsString(StringLengths.Name).Nullable()
            .WithColumn("PaymentId").AsGuid().Nullable()
            .WithColumn("PaidAt").AsDateTimeOffset().Nullable()
            .WithColumn("CancellationReason").AsAnsiString(30).Nullable()
            .WithColumn("ClosedAt").AsDateTimeOffset().Nullable()
            .WithColumn("RejectedPayments").AsString(int.MaxValue).NotNullable()
            .WithColumn("Version").AsInt64().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();
        Create.Index("IX_Orders_TenantId_PerformanceId_State").OnTable("Orders").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("PerformanceId").Ascending().OnColumn("State").Ascending();
        Create.Index("IX_Orders_TenantId_PlacedAt").OnTable("Orders").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("PlacedAt").Descending();
        Create.Index("IX_Orders_TenantId_CustomerId_PlacedAt").OnTable("Orders").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("CustomerId").Ascending().OnColumn("PlacedAt").Descending();

        Create.Table("DiscountCodes").InSchema(SchemaName)
            .WithColumn("Id").AsGuid().NotNullable().PrimaryKey("PK_DiscountCodes")
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("Code").AsString(DiscountCodeConstants.CodeMaxLength).NotNullable()
            .WithColumn("Percentage").AsInt32().NotNullable()
            .WithColumn("ValidFrom").AsDateTimeOffset().NotNullable()
            .WithColumn("ValidUntil").AsDateTimeOffset().NotNullable()
            .WithColumn("MaxRedemptions").AsInt32().NotNullable()
            .WithColumn("PerformanceId").AsGuid().Nullable()
            .WithColumn("IsActive").AsBoolean().NotNullable()
            .WithColumn("Redemptions").AsString(int.MaxValue).NotNullable()
            .WithColumn("RedemptionCount").AsInt32().NotNullable()
            .WithColumn("Version").AsInt64().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();
        Create.Index("UX_DiscountCodes_TenantId_Code").OnTable("DiscountCodes").InSchema(SchemaName)
            .OnColumn("TenantId").Ascending().OnColumn("Code").Ascending().WithOptions().Unique();
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
