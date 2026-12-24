using FluentMigrator;

namespace Moderato.Migrations;

/// <summary>Turns the text tenant ids of a module's schema into GUIDs (ADR-0064): every text column <c>TenantId</c>
/// with its indexes and keys, waiting outbox messages and idempotency records. The Migrator's
/// <c>Moderato:MultiTenancy:Tenants</c> names the GUID per old text (the slug); a text without a tenant stops it.
/// Derive one per module: <c>[Migration(…)] class ConvertTenantIds() : TenantIdMigration(schema);</c></summary>
/// <param name="schema">The module's schema.</param>
public abstract class TenantIdMigration(
    string schema
) : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        SchemaName.ThrowIfNotPlain(schema, nameof(schema));
        var tenants = ConfiguredTenantIds.Current;
        Execute.WithConnection(
            (connection, transaction) => new TenantIdConversion(connection, transaction, schema, tenants).Run());
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
