using FluentMigrator;
using Moderato.Contracts;
using Reservations.Domain.Shared;

namespace Reservations.Database.Migrations.Migrations;

[Migration(2026_12_23_0001, "reservations: enum columns with the shared code length")]
public sealed class M_20261223_0001_WidenEnumColumns : Migration
{
    private const string SchemaName = ReservationsNames.Schema;

    public override void Up()
    {
        Alter.Column("PriceLevel").OnTable("Seatings").InSchema(SchemaName)
            .AsAnsiString(StringLengths.Code).NotNullable();
        Alter.Column("ClosedReason").OnTable("Seatings").InSchema(SchemaName)
            .AsAnsiString(StringLengths.Code).Nullable();
        Alter.Column("State").OnTable("SeatingSeats").InSchema(SchemaName)
            .AsAnsiString(StringLengths.Code).NotNullable();
        Alter.Column("State").OnTable("Orders").InSchema(SchemaName)
            .AsAnsiString(StringLengths.Code).NotNullable();
        Alter.Column("PriceLevel").OnTable("Orders").InSchema(SchemaName)
            .AsAnsiString(StringLengths.Code).NotNullable();
        Alter.Column("CancellationReason").OnTable("Orders").InSchema(SchemaName)
            .AsAnsiString(StringLengths.Code).Nullable();
        Alter.Column("TicketType").OnTable("OrderLines").InSchema(SchemaName)
            .AsAnsiString(StringLengths.Code).NotNullable();
    }

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
