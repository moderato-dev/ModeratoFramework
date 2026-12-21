using FluentMigrator;
using Reservations.Domain.Shared;
using Reservations.Domain.Shared.Seatings;

namespace Reservations.Database.Migrations;

/// <summary>
/// EF Core maps the aggregates directly (ADR-0050): a seating's seats and an order's lines move from JSON columns to
/// owned child tables (tenant column, audit columns), copied in their stored order. Rejected payments and redemptions
/// stay JSON arrays of IDs (EF Core primitive collections, same format). Expand only: the JSON and count columns no
/// longer mapped become nullable and stay until a later release drops them.
/// </summary>
[Migration(2026_12_20_0001, "reservations: seating seats and order lines as child tables")]
public sealed class MoveSeatsAndLinesToChildTables : Migration
{
    private const string SchemaName = ReservationsNames.Schema;

    /// <inheritdoc />
    public override void Up()
    {
        Create.Table("SeatingSeats").InSchema(SchemaName)
            .WithColumn("PerformanceId").AsGuid().NotNullable().PrimaryKey("PK_SeatingSeats")
                .ForeignKey("FK_SeatingSeats_Seatings", SchemaName, "Seatings", "Id")
            .WithColumn("Id").AsInt32().NotNullable().PrimaryKey("PK_SeatingSeats").Identity()
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("Label").AsString(SeatingConstants.LabelMaxLength).NotNullable()
            .WithColumn("Row").AsString(SeatingConstants.LabelMaxLength).NotNullable()
            .WithColumn("Zone").AsString(SeatingConstants.ZoneMaxLength).NotNullable()
            .WithColumn("State").AsAnsiString(20).NotNullable()
            .WithColumn("OrderId").AsGuid().Nullable()
            .WithColumn("HeldUntil").AsDateTimeOffset().Nullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();

        Create.Table("OrderLines").InSchema(SchemaName)
            .WithColumn("OrderId").AsGuid().NotNullable().PrimaryKey("PK_OrderLines").ForeignKey(
                "FK_OrderLines_Orders",
                SchemaName,
                "Orders",
                "Id")
            .WithColumn("Id").AsInt32().NotNullable().PrimaryKey("PK_OrderLines").Identity()
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("Seat").AsString(SeatingConstants.LabelMaxLength).NotNullable()
            .WithColumn("Row").AsString(SeatingConstants.LabelMaxLength).NotNullable()
            .WithColumn("Zone").AsString(SeatingConstants.ZoneMaxLength).NotNullable()
            .WithColumn("TicketType").AsAnsiString(20).NotNullable()
            .WithColumn("UnitPriceInCents").AsInt32().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();

        // The stored JSON (camelCase, enums by name): seats [{"label","row","zone","state","orderId","heldUntil"}],
        // lines [{"seat","row","zone","ticketType","unitPriceInCents"}].
        Execute.Sql($"""
            INSERT INTO [{SchemaName}].[SeatingSeats] (PerformanceId, TenantId, Label, [Row], Zone, State, OrderId, HeldUntil, CreatedAt, CreatedBy, ChangedAt, ChangedBy)
            SELECT s.Id, s.TenantId, JSON_VALUE(seat.[value], '$.label'), JSON_VALUE(seat.[value], '$.row'), JSON_VALUE(seat.[value], '$.zone'),
                   JSON_VALUE(seat.[value], '$.state'), TRY_CAST(JSON_VALUE(seat.[value], '$.orderId') AS uniqueidentifier),
                   TRY_CAST(JSON_VALUE(seat.[value], '$.heldUntil') AS datetimeoffset), s.CreatedAt, s.CreatedBy, s.ChangedAt, s.ChangedBy
            FROM [{SchemaName}].[Seatings] s
            CROSS APPLY OPENJSON(s.Seats) seat
            ORDER BY s.Id, CAST(seat.[key] AS int);

            INSERT INTO [{SchemaName}].[OrderLines] (OrderId, TenantId, Seat, [Row], Zone, TicketType, UnitPriceInCents, CreatedAt, CreatedBy, ChangedAt, ChangedBy)
            SELECT o.Id, o.TenantId, JSON_VALUE(line.[value], '$.seat'), JSON_VALUE(line.[value], '$.row'), JSON_VALUE(line.[value], '$.zone'),
                   JSON_VALUE(line.[value], '$.ticketType'), CAST(JSON_VALUE(line.[value], '$.unitPriceInCents') AS int),
                   o.CreatedAt, o.CreatedBy, o.ChangedAt, o.ChangedBy
            FROM [{SchemaName}].[Orders] o
            CROSS APPLY OPENJSON(o.Lines) line
            ORDER BY o.Id, CAST(line.[key] AS int);
            """);

        Alter.Column("Seats").OnTable("Seatings").InSchema(SchemaName).AsString(int.MaxValue).Nullable();
        Alter.Column("SeatCount").OnTable("Seatings").InSchema(SchemaName).AsInt32().Nullable();
        Alter.Column("Lines").OnTable("Orders").InSchema(SchemaName).AsString(int.MaxValue).Nullable();
        Alter.Column("SubtotalInCents").OnTable("Orders").InSchema(SchemaName).AsInt32().Nullable();
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
