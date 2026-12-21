using Catalog.Domain.Shared;
using Catalog.Domain.Shared.Halls;
using FluentMigrator;

namespace Catalog.Database.Migrations;

/// <summary>
/// EF Core maps the aggregates directly (ADR-0050): a hall's seats and a performance's prices move from JSON columns to
/// owned child tables (tenant column, audit columns), copied in layout order. Expand only: the JSON columns become
/// nullable and stay until a later release drops them.
/// </summary>
[Migration(2026_12_20_0001, "catalog: hall seats and performance prices as child tables")]
public sealed class MoveSeatsAndPricesToChildTables : Migration
{
    private const string SchemaName = CatalogNames.Schema;

    /// <inheritdoc />
    public override void Up()
    {
        Create.Table("HallSeats").InSchema(SchemaName)
            .WithColumn("HallId").AsGuid().NotNullable().PrimaryKey("PK_HallSeats").ForeignKey(
                "FK_HallSeats_Halls",
                SchemaName,
                "Halls",
                "Id")
            .WithColumn("Id").AsInt32().NotNullable().PrimaryKey("PK_HallSeats").Identity()
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("Zone").AsString(HallConstants.ZoneNameMaxLength).NotNullable()
            .WithColumn("Row").AsString(HallConstants.LabelMaxLength).NotNullable()
            .WithColumn("Seat").AsString(HallConstants.LabelMaxLength).NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();

        Create.Table("PerformancePrices").InSchema(SchemaName)
            .WithColumn("PerformanceId").AsGuid().NotNullable().PrimaryKey("PK_PerformancePrices")
                .ForeignKey("FK_PerformancePrices_Performances", SchemaName, "Performances", "Id")
            .WithColumn("Id").AsInt32().NotNullable().PrimaryKey("PK_PerformancePrices").Identity()
            .WithColumn("TenantId").AsAnsiString(63).NotNullable()
            .WithColumn("Zone").AsString(HallConstants.ZoneNameMaxLength).NotNullable()
            .WithColumn("TicketType").AsAnsiString(20).NotNullable()
            .WithColumn("AmountInCents").AsInt32().NotNullable()
            .WithColumn("CreatedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("CreatedBy").AsString(128).Nullable()
            .WithColumn("ChangedAt").AsDateTimeOffset().NotNullable()
            .WithColumn("ChangedBy").AsString(128).Nullable();

        // The stored JSON (camelCase): [{"name","rows":[{"label","seats":["A1"]}]}] and
        // [{"zone","ticketType","amountInCents"}].
        Execute.Sql($"""
            INSERT INTO [{SchemaName}].[HallSeats] (HallId, TenantId, Zone, [Row], Seat, CreatedAt, CreatedBy, ChangedAt, ChangedBy)
            SELECT h.Id, h.TenantId, JSON_VALUE(z.[value], '$.name'), JSON_VALUE(r.[value], '$.label'), s.[value],
                   h.CreatedAt, h.CreatedBy, h.ChangedAt, h.ChangedBy
            FROM [{SchemaName}].[Halls] h
            CROSS APPLY OPENJSON(h.Layout) z
            CROSS APPLY OPENJSON(z.[value], '$.rows') r
            CROSS APPLY OPENJSON(r.[value], '$.seats') s
            ORDER BY h.Id, CAST(z.[key] AS int), CAST(r.[key] AS int), CAST(s.[key] AS int);

            INSERT INTO [{SchemaName}].[PerformancePrices] (PerformanceId, TenantId, Zone, TicketType, AmountInCents, CreatedAt, CreatedBy, ChangedAt, ChangedBy)
            SELECT p.Id, p.TenantId, JSON_VALUE(price.[value], '$.zone'), JSON_VALUE(price.[value], '$.ticketType'),
                   CAST(JSON_VALUE(price.[value], '$.amountInCents') AS int), p.CreatedAt, p.CreatedBy, p.ChangedAt, p.ChangedBy
            FROM [{SchemaName}].[Performances] p
            CROSS APPLY OPENJSON(p.Prices) price
            ORDER BY p.Id, CAST(price.[key] AS int);
            """);

        Alter.Column("Layout").OnTable("Halls").InSchema(SchemaName).AsString(int.MaxValue).Nullable();
        Alter.Column("Prices").OnTable("Performances").InSchema(SchemaName).AsString(int.MaxValue).Nullable();
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
