using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>The sessions of the users and their sign-in history, and the stamp that ends them all. Frozen. Public only
/// because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_25_0001, "identity: user sessions")]
public sealed class M_20261225_0001_AddUserSessions : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        ALTER TABLE [identity].[AspNetUsers] ADD [SessionStamp] uniqueidentifier NOT NULL
            CONSTRAINT [DF_AspNetUsers_SessionStamp] DEFAULT NEWID();
        CREATE TABLE [identity].[UserSessions] (
            [Id] uniqueidentifier NOT NULL,
            [UserId] uniqueidentifier NOT NULL,
            [SessionId] nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
            [UserStamp] uniqueidentifier NOT NULL,
            [Scheme] nvarchar(128) NOT NULL,
            [UserAgent] nvarchar(512) NULL,
            [IpAddress] nvarchar(64) NULL,
            [SignedInAt] datetimeoffset NOT NULL,
            [LastSeenAt] datetimeoffset NOT NULL,
            [ExpiresAt] datetimeoffset NOT NULL,
            [EndedAt] datetimeoffset NULL,
            CONSTRAINT [PK_UserSessions] PRIMARY KEY ([Id]),
            CONSTRAINT [FK_UserSessions_AspNetUsers_UserId] FOREIGN KEY ([UserId])
                REFERENCES [identity].[AspNetUsers] ([Id]) ON DELETE CASCADE
        );
        CREATE UNIQUE INDEX [IX_UserSessions_SessionId] ON [identity].[UserSessions] ([SessionId]);
        CREATE INDEX [IX_UserSessions_UserId_SignedInAt] ON [identity].[UserSessions] ([UserId], [SignedInAt]);
        CREATE INDEX [IX_UserSessions_SignedInAt] ON [identity].[UserSessions] ([SignedInAt]);
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
