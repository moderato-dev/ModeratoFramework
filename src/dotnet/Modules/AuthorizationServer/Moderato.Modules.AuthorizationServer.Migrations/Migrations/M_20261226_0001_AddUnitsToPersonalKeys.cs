using FluentMigrator;

namespace Moderato.Modules.AuthorizationServer.Migrations.Migrations;

/// <summary>Version 3 of the authorization server: the units a personal key is limited to (empty: not limited).
/// Frozen. Public only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_26_0001, "authorization server: personal keys limited to units")]
public sealed class M_20261226_0001_AddUnitsToPersonalKeys : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        ALTER TABLE [oauth].[PersonalKeys] ADD [Units] nvarchar(max) NOT NULL
            CONSTRAINT [DF_PersonalKeys_Units] DEFAULT N'';
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
