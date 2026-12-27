using FluentMigrator;
using Moderato.Migrations;

namespace Moderato.Modules.NotificationTemplates.Migrations.Migrations;

/// <summary>Version 1 of the notification template module: its outbox and inbox, and the versions of the changed
/// texts. Frozen: a later layout ships as a new migration. Public only because FluentMigrator finds exported
/// migrations.</summary>
[Migration(2026_12_26_0001, "notificationTemplates: text versions")]
public sealed class M_20261226_0001_CreateNotificationTemplates : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql(OutboxTableScripts.CreateV1(NotificationTemplatesMigrations.Schema));
        Execute.Sql("""
            CREATE TABLE [notificationTemplates].[TemplateTextVersions] (
                [Id] uniqueidentifier NOT NULL,
                [TenantId] uniqueidentifier NULL,
                [TypeKey] varchar(190) NOT NULL,
                [Channel] varchar(32) NOT NULL,
                [Language] varchar(16) NOT NULL,
                [Number] bigint NOT NULL,
                [Title] nvarchar(200) NULL,
                [Body] nvarchar(2000) NULL,
                [ChangedAt] datetimeoffset NOT NULL,
                [ChangedBy] nvarchar(128) NULL,
                CONSTRAINT [PK_TemplateTextVersions] PRIMARY KEY CLUSTERED ([Id])
            );
            CREATE UNIQUE INDEX [UX_TemplateTextVersions_Number]
                ON [notificationTemplates].[TemplateTextVersions] ([TypeKey], [Channel], [Language], [TenantId], [Number]);
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
