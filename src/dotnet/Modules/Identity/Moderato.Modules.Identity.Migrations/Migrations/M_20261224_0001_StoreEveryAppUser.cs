using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>Version 2 of the identity module (ADR-0062): the accounts become the app users of every sign-in scheme.
/// The id becomes a GUID (a preview account keeps its own; an id that is not a GUID stops the migration), with display
/// name, enabled state, roles and case-sensitive login keys. Frozen. Public only because FluentMigrator finds exported
/// migrations.</summary>
[Migration(2026_12_24_0001, "identity: app users of every scheme")]
public sealed class M_20261224_0001_StoreEveryAppUser : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql("""
            DECLARE @id nvarchar(450) = (SELECT TOP (1) [Id] FROM [identity].[AspNetUsers]
                WHERE LEN([Id]) <> 36 OR TRY_CONVERT(uniqueidentifier, [Id]) IS NULL ORDER BY [Id]);
            IF @id IS NOT NULL
            BEGIN
                DECLARE @message nvarchar(2048) = CONCAT('The id ''', LEFT(@id, 100),
                    ''' of an account in [identity].[AspNetUsers] is not a GUID: give that account a new GUID as id (also in its claims, logins and tokens) and run the Migrator again.');
                THROW 50000, @message, 1;
            END;
            """);
        Execute.Sql("""
            ALTER TABLE [identity].[AspNetUserClaims] DROP CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId];
            ALTER TABLE [identity].[AspNetUserLogins] DROP CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId];
            ALTER TABLE [identity].[AspNetUserTokens] DROP CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId];
            DROP INDEX [IX_AspNetUserClaims_UserId] ON [identity].[AspNetUserClaims];
            DROP INDEX [IX_AspNetUserLogins_UserId] ON [identity].[AspNetUserLogins];
            ALTER TABLE [identity].[AspNetUserLogins] DROP CONSTRAINT [PK_AspNetUserLogins];
            ALTER TABLE [identity].[AspNetUserTokens] DROP CONSTRAINT [PK_AspNetUserTokens];
            ALTER TABLE [identity].[AspNetUsers] DROP CONSTRAINT [PK_AspNetUsers];

            ALTER TABLE [identity].[AspNetUsers] ALTER COLUMN [Id] uniqueidentifier NOT NULL;
            ALTER TABLE [identity].[AspNetUserClaims] ALTER COLUMN [UserId] uniqueidentifier NOT NULL;
            ALTER TABLE [identity].[AspNetUserLogins] ALTER COLUMN [UserId] uniqueidentifier NOT NULL;
            ALTER TABLE [identity].[AspNetUserTokens] ALTER COLUMN [UserId] uniqueidentifier NOT NULL;
            ALTER TABLE [identity].[AspNetUserLogins] ALTER COLUMN [LoginProvider] nvarchar(128) COLLATE Latin1_General_100_BIN2 NOT NULL;
            ALTER TABLE [identity].[AspNetUserLogins] ALTER COLUMN [ProviderKey] nvarchar(256) COLLATE Latin1_General_100_BIN2 NOT NULL;
            ALTER TABLE [identity].[AspNetUsers] ADD [DisplayName] nvarchar(256) NULL, [IsEnabled] bit NULL;
            """);
        Execute.Sql("""
            UPDATE [identity].[AspNetUsers] SET [IsEnabled] = 1,
                [DisplayName] = COALESCE([UserName], [Email], CONVERT(nvarchar(36), [Id]));
            """);
        Execute.Sql("""
            ALTER TABLE [identity].[AspNetUsers] ALTER COLUMN [DisplayName] nvarchar(256) NOT NULL;
            ALTER TABLE [identity].[AspNetUsers] ALTER COLUMN [IsEnabled] bit NOT NULL;

            ALTER TABLE [identity].[AspNetUsers] ADD CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id]);
            ALTER TABLE [identity].[AspNetUserLogins] ADD CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]);
            ALTER TABLE [identity].[AspNetUserTokens] ADD CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]);
            CREATE INDEX [IX_AspNetUserClaims_UserId] ON [identity].[AspNetUserClaims] ([UserId]);
            CREATE INDEX [IX_AspNetUserLogins_UserId] ON [identity].[AspNetUserLogins] ([UserId]);
            ALTER TABLE [identity].[AspNetUserClaims] ADD CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[AspNetUsers] ([Id]) ON DELETE CASCADE;
            ALTER TABLE [identity].[AspNetUserLogins] ADD CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[AspNetUsers] ([Id]) ON DELETE CASCADE;
            ALTER TABLE [identity].[AspNetUserTokens] ADD CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[AspNetUsers] ([Id]) ON DELETE CASCADE;

            CREATE TABLE [identity].[AppUserRoles] (
                [UserId] uniqueidentifier NOT NULL,
                [Role] nvarchar(256) COLLATE Latin1_General_100_BIN2 NOT NULL,
                CONSTRAINT [PK_AppUserRoles] PRIMARY KEY ([UserId], [Role]),
                CONSTRAINT [FK_AppUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [identity].[AspNetUsers] ([Id]) ON DELETE CASCADE
            );
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
