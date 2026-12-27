using FluentMigrator;
using Reservations.Domain.Shared;

namespace Reservations.Database.Migrations.Migrations;

[Migration(2026_12_25_0001, "reservations: drop the JSON columns the child tables replaced")]
public sealed class M_20261225_0001_DropSeatAndLineJson : Migration
{
    private const string SchemaName = ReservationsNames.Schema;

    public override void Up()
    {
        Delete.Column("Seats").Column("SeatCount").FromTable("Seatings").InSchema(SchemaName);
        Delete.Column("Lines").Column("SubtotalInCents").FromTable("Orders").InSchema(SchemaName);
    }

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
