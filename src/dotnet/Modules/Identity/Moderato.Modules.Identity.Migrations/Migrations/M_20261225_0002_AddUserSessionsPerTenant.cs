using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>The tenant of a session, only for an app with users per tenant
/// (<c>AddIdentity(hasUsersPerTenant: true)</c>). Frozen. Public only because FluentMigrator finds exported
/// migrations.</summary>
[Migration(2026_12_25_0002, "identity: user sessions per tenant")]
[Tags(IdentityMigrations.UsersPerTenantTag)]
public sealed class M_20261225_0002_AddUserSessionsPerTenant : Migration
{
    /// <inheritdoc />
    public override void Up() =>
        Execute.Sql("ALTER TABLE [identity].[UserSessions] ADD [TenantId] uniqueidentifier NULL;");

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
