using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>The first admin of a tenant, named by e-mail address before the first sign-in, only for an app with users
/// per tenant (<c>AddIdentity(hasUsersPerTenant: true)</c>). Frozen. Public only because FluentMigrator finds exported
/// migrations.</summary>
[Migration(2026_12_24_0006, "identity: named tenant admins")]
[Tags(IdentityMigrations.UsersPerTenantTag)]
public sealed class M_20261224_0006_AddNamedTenantAdmins : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        CREATE TABLE [identity].[NamedTenantAdmins] (
            [Id] uniqueidentifier NOT NULL,
            [Email] nvarchar(256) NOT NULL,
            [TenantId] uniqueidentifier NULL,
            CONSTRAINT [PK_NamedTenantAdmins] PRIMARY KEY ([Id])
        );
        CREATE UNIQUE INDEX [IX_NamedTenantAdmins_TenantId] ON [identity].[NamedTenantAdmins] ([TenantId]);
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
