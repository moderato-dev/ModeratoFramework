using FluentMigrator;
using Moderato.Migrations;

namespace Moderato.Modules.Settings.Migrations.Migrations;

/// <summary>Version 1 of the settings module: the stored values, the revision every change increases, and the outbox of
/// the audit records. Frozen. Public only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_24_0001, "settings: values")]
public sealed class M_20261224_0001_CreateSettingValues : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql(OutboxTableScripts.CreateV1(SettingsMigrations.Schema));
        Execute.Sql("""
            CREATE TABLE [settings].[SettingValues] (
                [Layer] varchar(16) NOT NULL,
                [Scope] nvarchar(128) NOT NULL,
                [Key] nvarchar(190) NOT NULL,
                [Value] nvarchar(max) NOT NULL,
                CONSTRAINT [PK_SettingValues] PRIMARY KEY CLUSTERED ([Layer], [Scope], [Key])
            );
            CREATE TABLE [settings].[SettingsRevision] (
                [Id] tinyint NOT NULL,
                [Revision] bigint NOT NULL,
                CONSTRAINT [PK_SettingsRevision] PRIMARY KEY CLUSTERED ([Id]),
                CONSTRAINT [CK_SettingsRevision_SingleRow] CHECK ([Id] = 1)
            );
            INSERT INTO [settings].[SettingsRevision] ([Id], [Revision]) VALUES (1, 0);
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
