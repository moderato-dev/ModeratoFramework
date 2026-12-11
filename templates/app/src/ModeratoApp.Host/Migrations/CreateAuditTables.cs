using FluentMigrator;
using Moderato.Modules.Audit;

namespace ModeratoApp.Host.Migrations;

/// <summary>
/// The audit module's table, from its frozen V1 script. The host owns it: <c>Moderato.Modules.Audit</c> ships the DDL, not a
/// migration tool. The schema comes with the version table (<see cref="AuditVersionTable.OwnsSchema"/>).
/// </summary>
[Migration(2026_03_01_0001, "audit: records")]
public sealed class CreateAuditTables : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql(AuditTables.CreateScriptV1());

    /// <inheritdoc />
    public override void Down() => throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
