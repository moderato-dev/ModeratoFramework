using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>Version 4 of the identity module: the roles managed in the app, and a role given on one unit. Frozen.
/// Public only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_24_0004, "identity: managed roles")]
public sealed class M_20261224_0004_AddManagedRoles : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE [identity].[AppUserRoles] DROP CONSTRAINT [PK_AppUserRoles];
            ALTER TABLE [identity].[AppUserRoles] ADD
                [UnitId] uniqueidentifier NULL,
                [Id] uniqueidentifier NOT NULL CONSTRAINT [DF_AppUserRoles_Id] DEFAULT NEWID();
            """);
        Execute.Sql("""
            ALTER TABLE [identity].[AppUserRoles] DROP CONSTRAINT [DF_AppUserRoles_Id];
            CREATE UNIQUE CLUSTERED INDEX [IX_AppUserRoles_UserId_UnitId_Role] ON [identity].[AppUserRoles] ([UserId], [UnitId], [Role]);
            ALTER TABLE [identity].[AppUserRoles] ADD CONSTRAINT [PK_AppUserRoles] PRIMARY KEY NONCLUSTERED ([Id]);
            CREATE INDEX [IX_AppUserRoles_Role] ON [identity].[AppUserRoles] ([Role]);
            CREATE INDEX [IX_AppUserRoles_UnitId] ON [identity].[AppUserRoles] ([UnitId]) WHERE [UnitId] IS NOT NULL;

            CREATE TABLE [identity].[Roles] (
                [Id] uniqueidentifier NOT NULL,
                [Key] nvarchar(256) COLLATE Latin1_General_100_BIN2 NOT NULL,
                [Name] nvarchar(128) NULL,
                [Description] nvarchar(256) NULL,
                [PermissionList] nvarchar(max) NOT NULL,
                [IsDisabled] bit NOT NULL,
                [IsDefault] bit NOT NULL,
                [Version] bigint NOT NULL,
                [CreatedAt] datetimeoffset NOT NULL,
                [CreatedBy] nvarchar(128) NULL,
                [ChangedAt] datetimeoffset NOT NULL,
                [ChangedBy] nvarchar(128) NULL,
                CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
            );
            CREATE UNIQUE INDEX [UX_Roles_Key] ON [identity].[Roles] ([Key]);
            CREATE UNIQUE INDEX [UX_Roles_Name] ON [identity].[Roles] ([Name]) WHERE [Name] IS NOT NULL;
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
