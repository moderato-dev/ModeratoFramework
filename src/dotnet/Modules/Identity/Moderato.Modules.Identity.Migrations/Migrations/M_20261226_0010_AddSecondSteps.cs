using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>The second step of local accounts, and passkeys as ASP.NET Core Identity stores them (schema version 3).
/// Frozen. Public only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_26_0010, "identity: second steps and passkeys")]
public sealed class M_20261226_0010_AddSecondSteps : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        CREATE TABLE [identity].[SecondSteps] (
            [UserId] uniqueidentifier NOT NULL,
            [AuthenticatorKey] nvarchar(max) NULL,
            [LastTimeStep] bigint NOT NULL,
            [RecoveryCodeHashes] nvarchar(max) NOT NULL,
            [IsSetUpRequired] bit NOT NULL,
            [ResetCodeSentAt] datetimeoffset NULL,
            CONSTRAINT [PK_SecondSteps] PRIMARY KEY ([UserId]),
            CONSTRAINT [FK_SecondSteps_AspNetUsers_UserId] FOREIGN KEY ([UserId])
                REFERENCES [identity].[AspNetUsers] ([Id]) ON DELETE CASCADE
        );
        CREATE TABLE [identity].[AspNetUserPasskeys] (
            [CredentialId] varbinary(1024) NOT NULL,
            [UserId] uniqueidentifier NOT NULL,
            [Data] nvarchar(max) NOT NULL,
            CONSTRAINT [PK_AspNetUserPasskeys] PRIMARY KEY ([CredentialId]),
            CONSTRAINT [FK_AspNetUserPasskeys_AspNetUsers_UserId] FOREIGN KEY ([UserId])
                REFERENCES [identity].[AspNetUsers] ([Id]) ON DELETE CASCADE
        );
        CREATE INDEX [IX_AspNetUserPasskeys_UserId] ON [identity].[AspNetUserPasskeys] ([UserId]);
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
