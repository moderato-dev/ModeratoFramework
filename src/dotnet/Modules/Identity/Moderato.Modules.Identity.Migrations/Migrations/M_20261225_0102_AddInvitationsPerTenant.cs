using FluentMigrator;

namespace Moderato.Modules.Identity.Migrations.Migrations;

/// <summary>The tenant of an invitation, only for an app with users per tenant
/// (<c>AddIdentity(hasUsersPerTenant: true)</c>). Frozen. Public only because FluentMigrator finds exported
/// migrations.</summary>
[Migration(2026_12_25_0102, "identity: invitations per tenant")]
[Tags(IdentityMigrations.UsersPerTenantTag)]
public sealed class M_20261225_0102_AddInvitationsPerTenant : Migration
{
    /// <inheritdoc />
    public override void Up() => Execute.Sql("""
        ALTER TABLE [identity].[Invitations] ADD [TenantId] uniqueidentifier NULL;
        DROP INDEX [UX_Invitations_Email] ON [identity].[Invitations];
        EXEC(N'CREATE UNIQUE INDEX [UX_Invitations_Email] ON [identity].[Invitations] ([TenantId], [Email]);');
        """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
