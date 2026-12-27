using FluentMigrator;
using Moderato.Migrations;

namespace Moderato.Modules.MailTemplates.Migrations.Migrations;

/// <summary>Version 1 of the mail template module: its outbox and inbox, and the versions of the changed texts. Frozen:
/// a later layout ships as a new migration. Public only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_25_0002, "mailTemplates: mail text versions")]
public sealed class M_20261225_0002_CreateMailTemplates : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql(OutboxTableScripts.CreateV1(MailTemplatesMigrations.Schema));
        Execute.Sql("""
            CREATE TABLE [mailTemplates].[MailTextVersions] (
                [Id] uniqueidentifier NOT NULL,
                [TenantId] uniqueidentifier NULL,
                [MailType] varchar(190) NOT NULL,
                [Language] varchar(16) NOT NULL,
                [Number] bigint NOT NULL,
                [Subject] nvarchar(200) NULL,
                [Body] nvarchar(max) NULL,
                [ChangedAt] datetimeoffset NOT NULL,
                [ChangedBy] nvarchar(128) NULL,
                CONSTRAINT [PK_MailTextVersions] PRIMARY KEY CLUSTERED ([Id])
            );
            CREATE UNIQUE INDEX [UX_MailTextVersions_Number]
                ON [mailTemplates].[MailTextVersions] ([MailType], [Language], [TenantId], [Number]);
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
