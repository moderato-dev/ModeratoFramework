using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>What the users choose on their account page, and which values the identity provider decides about. Frozen.
/// Public only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_25_0020, "identity: user profiles")]
public sealed class M_20261225_0020_AddUserProfiles : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        ALTER TABLE [identity].[AspNetUsers] ADD
            [IsNameFromProvider] bit NOT NULL CONSTRAINT [DF_AspNetUsers_IsNameFromProvider] DEFAULT 0,
            [IsEmailFromProvider] bit NOT NULL CONSTRAINT [DF_AspNetUsers_IsEmailFromProvider] DEFAULT 0;
        CREATE TABLE [identity].[UserProfiles] (
            [UserId] uniqueidentifier NOT NULL,
            [Language] nvarchar(64) NULL,
            [TimeZone] nvarchar(64) NULL,
            [AvatarFileId] uniqueidentifier NULL,
            [FieldValues] nvarchar(max) NOT NULL,
            [Version] bigint NOT NULL,
            CONSTRAINT [PK_UserProfiles] PRIMARY KEY ([UserId]),
            CONSTRAINT [FK_UserProfiles_AspNetUsers_UserId] FOREIGN KEY ([UserId])
                REFERENCES [identity].[AspNetUsers] ([Id]) ON DELETE CASCADE
        );
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
