using FluentMigrator;
using Moderato.Migrations;

namespace Moderato.Modules.Files.Migrations.Migrations;

/// <summary>Version 1 of the files module: its outbox and inbox, and the file records. Frozen: a later layout ships as
/// a new migration. Public only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_24_0001, "files: records")]
public sealed class M_20261224_0001_CreateFiles : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql(OutboxTableScripts.CreateV1(FilesMigrations.Schema));
        Execute.Sql(FileTableScripts.CreateV1(FilesMigrations.Schema));
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
