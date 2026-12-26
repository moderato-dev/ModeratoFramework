using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>Every tenant has its own roles, only for an app with users per tenant
/// (<c>AddIdentity(hasUsersPerTenant: true)</c>): keys and names become unique within a tenant. Roles that exist stay
/// the platform's. Frozen. Public only because FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_24_0005, "identity: managed roles per tenant")]
[Tags(IdentityMigrations.UsersPerTenantTag)]
public sealed class M_20261224_0005_AddManagedRolesPerTenant : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        Execute.Sql("ALTER TABLE [identity].[Roles] ADD [TenantId] uniqueidentifier NULL;");
        Execute.Sql("""
            DROP INDEX [UX_Roles_Key] ON [identity].[Roles];
            DROP INDEX [UX_Roles_Name] ON [identity].[Roles];
            CREATE UNIQUE INDEX [UX_Roles_Key] ON [identity].[Roles] ([TenantId], [Key]);
            CREATE UNIQUE INDEX [UX_Roles_Name] ON [identity].[Roles] ([TenantId], [Name]) WHERE [Name] IS NOT NULL;
            ALTER TABLE [identity].[AppUserRoles] WITH NOCHECK ADD CONSTRAINT [CK_AppUserRoles_UnitInTenant] CHECK ([UnitId] IS NULL OR [TenantId] IS NOT NULL);
            """);
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
