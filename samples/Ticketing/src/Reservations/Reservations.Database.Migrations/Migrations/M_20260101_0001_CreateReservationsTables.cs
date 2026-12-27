using FluentMigrator;
using Moderato.Migrations;
using Reservations.Domain.Shared;

namespace Reservations.Database.Migrations.Migrations;

[Migration(2026_01_01_0001, "reservations: outbox, inbox, idempotency")]
public sealed class M_20260101_0001_CreateReservationsTables : Migration
{
    private const string SchemaName = ReservationsNames.Schema;

    public override void Up()
    {
        // The schema itself is created with the module's history table (ModuleVersionTable owns it).
        Execute.Sql(OutboxTableScripts.CreateV1(SchemaName));
        Execute.Sql(IdempotencyTableScripts.CreateV1(SchemaName));
    }

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
