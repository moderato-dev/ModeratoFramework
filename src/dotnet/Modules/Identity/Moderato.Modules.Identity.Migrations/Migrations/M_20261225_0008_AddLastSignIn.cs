using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>When each user last signed in, for the list of users; empty until the next sign-in. Frozen. Public only
/// because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_25_0008, "identity: last sign-in")]
public sealed class M_20261225_0008_AddLastSignIn : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql(
        "ALTER TABLE [identity].[AspNetUsers] ADD [LastSignInAt] datetimeoffset NULL;");

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
