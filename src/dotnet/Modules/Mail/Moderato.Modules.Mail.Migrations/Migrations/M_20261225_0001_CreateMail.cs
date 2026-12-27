using FluentMigrator;
using Moderato.Migrations;

namespace Moderato.Modules.Mail.Migrations.Migrations;

/// <summary>Version 1 of the mail module: its outbox and inbox, and the failed mails. Frozen: a later layout ships as
/// a new migration. Public only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_25_0001, "mail: failed mails")]
public sealed class M_20261225_0001_CreateMail : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql(OutboxTableScripts.CreateV1(MailMigrations.Schema));
        Execute.Sql("""
            CREATE TABLE [mail].[FailedMails] (
                [Id] uniqueidentifier NOT NULL,
                [Template] nvarchar(190) NOT NULL,
                [FailedAt] datetimeoffset NOT NULL,
                [Error] nvarchar(400) NOT NULL,
                [TenantId] uniqueidentifier NULL,
                [Payload] nvarchar(max) NOT NULL,
                CONSTRAINT [PK_FailedMails] PRIMARY KEY CLUSTERED ([Id])
            );
            CREATE INDEX [IX_FailedMails_FailedAt] ON [mail].[FailedMails] ([FailedAt]);
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
