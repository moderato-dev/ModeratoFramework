using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>The open invitations: the hash of the link, never the link. Frozen. Public only because FluentMigrator
/// finds exported migrations.</summary>
[Migration(2026_12_25_0101, "identity: invitations")]
public sealed class M_20261225_0101_AddInvitations : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        CREATE TABLE [identity].[Invitations] (
            [Id] uniqueidentifier NOT NULL,
            [Email] nvarchar(256) NOT NULL,
            [TokenHash] nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
            [RoleList] nvarchar(max) NOT NULL,
            [UnitId] uniqueidentifier NULL,
            [InvitedAt] datetimeoffset NOT NULL,
            [SentAt] datetimeoffset NOT NULL,
            [ExpiresAt] datetimeoffset NOT NULL,
            CONSTRAINT [PK_Invitations] PRIMARY KEY ([Id])
        );
        CREATE UNIQUE INDEX [IX_Invitations_TokenHash] ON [identity].[Invitations] ([TokenHash]);
        CREATE UNIQUE INDEX [UX_Invitations_Email] ON [identity].[Invitations] ([Email]);
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
