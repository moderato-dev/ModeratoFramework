using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>When the roles of each user were last taken over from outside the app; empty until then. Frozen. Public
/// only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_25_0009, "identity: last role sync")]
public sealed class M_20261225_0009_AddRolesSyncedAt : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql(
        "ALTER TABLE [identity].[AspNetUsers] ADD [RolesSyncedAt] datetimeoffset NULL;");

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
