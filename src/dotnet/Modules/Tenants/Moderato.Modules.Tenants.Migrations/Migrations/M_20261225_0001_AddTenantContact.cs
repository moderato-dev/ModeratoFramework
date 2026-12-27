using FluentMigrator;

namespace Moderato.Modules.Tenants.Migrations.Migrations;

/// <summary>Version 2 of the tenant module: the contact of a tenant, for its own admins. Frozen. Public only because
/// FluentMigrator finds exported migrations.</summary>
[Migration(2026_12_25_0001, "tenants: contact of a tenant")]
public sealed class M_20261225_0001_AddTenantContact : Migration
{
    /// <inheritdoc />
    public override void Up() =>
        Execute.Sql("""
            ALTER TABLE [tenants].[Tenants] ADD
                [ContactName] nvarchar(128) NULL,
                [ContactEmail] nvarchar(256) NULL;
            """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
