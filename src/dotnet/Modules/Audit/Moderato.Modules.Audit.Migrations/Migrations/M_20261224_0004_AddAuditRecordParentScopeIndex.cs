using FluentMigrator;

namespace Moderato.Modules.Audit.Migrations.Migrations;

/// <summary>
/// Adds the index that finds what followed from a business action. Public only because FluentMigrator finds exported
/// migrations.
/// </summary>
[Migration(2026_12_24_0004, "audit: index on the parent scope")]
public sealed class M_20261224_0004_AddAuditRecordParentScopeIndex : Migration
{
    /// <inheritdoc />
    public override void Up() =>
        Execute.Sql("""
            CREATE INDEX [IX_AuditRecords_ParentScope] ON [audit].[AuditRecords] ([TenantId], [ParentScopeId]) INCLUDE ([ScopeId]) WHERE [ParentScopeId] IS NOT NULL;
            """);

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
