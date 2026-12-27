using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>Version 1 of the identity module: ASP.NET Core Identity's user tables (schema version 1: accounts, claims,
/// logins, tokens; no roles), as its EF Core store maps them, with login keys of 128/256 characters. The schema comes
/// with the history table. Frozen: a later layout ships as a new migration. Public only because FluentMigrator finds
/// exported migrations.</summary>
[Migration(2026_12_17_0001, "identity: accounts")]
public sealed class M_20261217_0001_CreateIdentityAccounts : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        CREATE TABLE [identity].[AspNetUsers] (
            [Id] nvarchar(450) NOT NULL,
            [UserName] nvarchar(256) NULL,
            [NormalizedUserName] nvarchar(256) NULL,
            [Email] nvarchar(256) NULL,
            [NormalizedEmail] nvarchar(256) NULL,
            [EmailConfirmed] bit NOT NULL,
            [PasswordHash] nvarchar(max) NULL,
            [SecurityStamp] nvarchar(max) NULL,
            [ConcurrencyStamp] nvarchar(max) NULL,
            [PhoneNumber] nvarchar(max) NULL,
            [PhoneNumberConfirmed] bit NOT NULL,
            [TwoFactorEnabled] bit NOT NULL,
            [LockoutEnd] datetimeoffset NULL,
            [LockoutEnabled] bit NOT NULL,
            [AccessFailedCount] int NOT NULL,
            CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
        );
        CREATE INDEX [EmailIndex] ON [identity].[AspNetUsers] ([NormalizedEmail]);
        CREATE UNIQUE INDEX [UserNameIndex] ON [identity].[AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;

        CREATE TABLE [identity].[AspNetUserClaims] (
            [Id] int IDENTITY(1, 1) NOT NULL,
            [UserId] nvarchar(450) NOT NULL,
            [ClaimType] nvarchar(max) NULL,
            [ClaimValue] nvarchar(max) NULL,
            CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
            CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[AspNetUsers] ([Id]) ON DELETE CASCADE
        );
        CREATE INDEX [IX_AspNetUserClaims_UserId] ON [identity].[AspNetUserClaims] ([UserId]);

        CREATE TABLE [identity].[AspNetUserLogins] (
            [LoginProvider] nvarchar(128) NOT NULL,
            [ProviderKey] nvarchar(256) NOT NULL,
            [ProviderDisplayName] nvarchar(max) NULL,
            [UserId] nvarchar(450) NOT NULL,
            CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
            CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[AspNetUsers] ([Id]) ON DELETE CASCADE
        );
        CREATE INDEX [IX_AspNetUserLogins_UserId] ON [identity].[AspNetUserLogins] ([UserId]);

        CREATE TABLE [identity].[AspNetUserTokens] (
            [UserId] nvarchar(450) NOT NULL,
            [LoginProvider] nvarchar(128) NOT NULL,
            [Name] nvarchar(128) NOT NULL,
            [Value] nvarchar(max) NULL,
            CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
            CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[AspNetUsers] ([Id]) ON DELETE CASCADE
        );
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
