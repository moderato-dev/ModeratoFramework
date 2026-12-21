using FluentMigrator;
using Moderato.Migrations;
using ModeratoModule.Domain.Shared;

namespace ModeratoModule.Database.Migrations;

/// <summary>
/// Version 1 of the module's tables: the framework's outbox, inbox and idempotency tables from their frozen V1 scripts.
/// An aggregate's table is added by a migration of its own (tenant column first in every index, audit columns). Never
/// edit an applied migration: add one. Expand → contract: drop or rename only in a later release than the code that
/// stops using it.
/// </summary>
[Migration(2026_01_01_0001, "moderato-module: outbox, inbox, idempotency")]
public sealed class CreateModeratoModuleTables : Migration
{
    private const string SchemaName = ModeratoModuleNames.Schema;

    /// <inheritdoc />
    public override void Up()
    {
        // The schema itself is created with the module's history table (ModuleVersionTable owns it).
        Execute.Sql(OutboxTableScripts.CreateV1(SchemaName));
        Execute.Sql(IdempotencyTableScripts.CreateV1(SchemaName));
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
