using FluentMigrator;

namespace Moderato.Modules.Settings.Migrations.Migrations;

/// <summary>Version 2 of the settings module: the encrypted secrets of <c>UseDatabaseSecretStore()</c>. Frozen. Public
/// only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_24_0002, "settings: secrets")]
public sealed class M_20261224_0002_CreateSettingSecrets : Migration
{
    /// <inheritdoc />
    public override void Up() =>
        Execute.Sql("""
            CREATE TABLE [settings].[SettingSecrets] (
                [Name] nvarchar(330) COLLATE Latin1_General_100_BIN2 NOT NULL,
                [ProtectedValue] varchar(max) NOT NULL,
                CONSTRAINT [PK_SettingSecrets] PRIMARY KEY CLUSTERED ([Name])
            );
            """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
