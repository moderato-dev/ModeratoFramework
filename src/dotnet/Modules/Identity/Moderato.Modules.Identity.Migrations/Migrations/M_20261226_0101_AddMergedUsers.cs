using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>A user that became one with another keeps its id, which is never used again. Frozen. Public only because
/// FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_26_0101, "identity: merged users")]
public sealed class M_20261226_0101_AddMergedUsers : Migration
{
    /// <inheritdoc />
    public override void Up() =>
        Execute.Sql("ALTER TABLE [identity].[AspNetUsers] ADD [MergedIntoId] uniqueidentifier NULL;");

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
