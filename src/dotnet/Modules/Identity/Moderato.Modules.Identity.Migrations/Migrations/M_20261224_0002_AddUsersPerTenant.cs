using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>The tenant next to the user, its logins and its roles, only for an app with users per tenant
/// (<c>AddIdentity(hasUsersPerTenant: true)</c>, ADR-0062): user names and logins become unique within a tenant. Users
/// that exist stay outside every tenant. Frozen. Public only because FluentMigrator finds exported
/// migrations.</summary>
[Migration(2026_12_24_0002, "identity: users per tenant")]
[Tags(IdentityMigrations.UsersPerTenantTag)]
public sealed class M_20261224_0002_AddUsersPerTenant : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE [identity].[AspNetUsers] ADD [TenantId] uniqueidentifier NULL;
            ALTER TABLE [identity].[AspNetUserLogins] ADD [TenantId] uniqueidentifier NULL;
            ALTER TABLE [identity].[AppUserRoles] ADD [TenantId] uniqueidentifier NULL;
            """);
        Execute.Sql("""
            DROP INDEX [UserNameIndex] ON [identity].[AspNetUsers];
            CREATE UNIQUE INDEX [UserNameIndex] ON [identity].[AspNetUsers] ([TenantId], [NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;
            ALTER TABLE [identity].[AspNetUserLogins] DROP CONSTRAINT [PK_AspNetUserLogins];
            ALTER TABLE [identity].[AspNetUserLogins] ADD CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey], [UserId]);
            CREATE UNIQUE INDEX [IX_AspNetUserLogins_TenantId_LoginProvider_ProviderKey] ON [identity].[AspNetUserLogins] ([TenantId], [LoginProvider], [ProviderKey]);
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
