using FluentMigrator;

namespace Moderato.Modules.Settings.Migrations;

/// <summary>Version 3 of the settings module: the corrections of values that no longer fit a limit. Frozen. Public only
/// because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_24_0003, "settings: corrections")]
public sealed class CreateSettingCorrections : Migration
{
    /// <inheritdoc />
    public override void Up() =>
        Execute.Sql("""
            CREATE TABLE [settings].[SettingCorrections] (
                [Id] nvarchar(128) NOT NULL,
                [Key] nvarchar(190) NOT NULL,
                [Correction] varchar(16) NOT NULL,
                [Limit] nvarchar(max) NULL,
                [RequestedBy] nvarchar(128) NULL,
                [RequestedAt] datetimeoffset(7) NOT NULL,
                [CompletedAt] datetimeoffset(7) NULL,
                CONSTRAINT [PK_SettingCorrections] PRIMARY KEY CLUSTERED ([Id])
            );
            """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
