using FluentMigrator;

namespace Moderato.Migrations.Bff.Migrations;

/// <summary>
/// The list of sessions of users the app does not store, such as Windows accounts, so they can be shown and ended.
/// Frozen. Public only because FluentMigrator finds exported migrations.
/// </summary>
[Migration(2026_12_25_0001, "bff: user sessions")]
public sealed class M_20261225_0001_CreateBffUserSessions : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        CREATE TABLE [bff].[UserSessions] (
            [Id] uniqueidentifier NOT NULL,
            [SessionId] nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
            [UserId] nvarchar(256) COLLATE Latin1_General_100_BIN2 NOT NULL,
            [TenantId] uniqueidentifier NULL,
            [Scheme] nvarchar(128) NOT NULL,
            [UserAgent] nvarchar(512) NULL,
            [IpAddress] nvarchar(64) NULL,
            [SignedInAt] datetimeoffset NOT NULL,
            [LastSeenAt] datetimeoffset NOT NULL,
            [ExpiresAt] datetimeoffset NOT NULL,
            [EndedAt] datetimeoffset NULL,
            CONSTRAINT [PK_UserSessions] PRIMARY KEY ([Id])
        );
        CREATE UNIQUE INDEX [IX_UserSessions_SessionId] ON [bff].[UserSessions] ([SessionId]);
        CREATE INDEX [IX_UserSessions_UserId_SignedInAt] ON [bff].[UserSessions] ([UserId], [SignedInAt]);
        CREATE INDEX [IX_UserSessions_SignedInAt] ON [bff].[UserSessions] ([SignedInAt]);
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
