using FluentMigrator;

namespace Moderato.Modules.Settings.Migrations.Migrations;

/// <summary>Version 3 of the settings module: the limits and locks of each layer. Frozen. Public only because
/// FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_24_0003, "settings: limits")]
public sealed class M_20261224_0003_CreateSettingLimits : Migration
{
    /// <inheritdoc />
    public override void Up() =>
        Execute.Sql("""
            CREATE TABLE [settings].[SettingLimits] (
                [Layer] varchar(16) NOT NULL,
                [Scope] nvarchar(128) NOT NULL,
                [Key] nvarchar(190) NOT NULL,
                [Limit] nvarchar(max) NULL,
                [IsLocked] bit NOT NULL,
                CONSTRAINT [PK_SettingLimits] PRIMARY KEY CLUSTERED ([Layer], [Scope], [Key])
            );
            """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
