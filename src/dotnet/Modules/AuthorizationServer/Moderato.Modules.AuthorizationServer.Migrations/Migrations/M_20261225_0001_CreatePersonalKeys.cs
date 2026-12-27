using FluentMigrator;

namespace Moderato.Modules.AuthorizationServer.Migrations.Migrations;

/// <summary>Version 2 of the authorization server: the personal keys, with the hash of the secret only. Frozen. Public
/// only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_25_0001, "authorization server: personal keys")]
public sealed class M_20261225_0001_CreatePersonalKeys : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        CREATE TABLE [oauth].[PersonalKeys] (
            [Id] uniqueidentifier NOT NULL,
            [UserId] nvarchar(100) NOT NULL,
            [Scheme] nvarchar(100) NOT NULL,
            [Name] nvarchar(100) NOT NULL,
            [Prefix] nvarchar(20) NOT NULL,
            [Groups] nvarchar(max) NOT NULL,
            [Tenants] nvarchar(max) NOT NULL,
            [SecretHash] binary(32) NOT NULL,
            [CreatedAt] datetimeoffset NOT NULL,
            [ExpiresAt] datetimeoffset NOT NULL,
            [RevokedAt] datetimeoffset NULL,
            [LastUsedAt] datetimeoffset NULL,
            CONSTRAINT [PK_PersonalKeys] PRIMARY KEY ([Id])
        );
        CREATE INDEX [IX_PersonalKeys_UserId] ON [oauth].[PersonalKeys] ([UserId]);
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
