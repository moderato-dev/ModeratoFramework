using FluentMigrator;
using Moderato.Migrations;
using ModeratoModule.Domain.Shared;

namespace ModeratoModule.Database.Migrations.Migrations;

[Migration(2026_01_01_0001, "moderatoModule: outbox, inbox, idempotency")]
public sealed class M_20260101_0001_CreateModeratoModuleTables : Migration
{
    private const string SchemaName = ModeratoModuleNames.Module;

    public override void Up()
    {
        // The schema itself is created with the module's history table (ModuleVersionTable owns it).
        Execute.Sql(OutboxTableScripts.CreateV1(SchemaName));
        Execute.Sql(IdempotencyTableScripts.CreateV2(SchemaName));
    }

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
