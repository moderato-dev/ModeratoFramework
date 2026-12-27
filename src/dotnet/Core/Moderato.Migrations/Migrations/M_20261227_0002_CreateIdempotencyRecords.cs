using FluentMigrator;
using FluentMigrator.Runner.VersionTableInfo;

namespace Moderato.Migrations.Framework.Migrations;

/// <summary>A module's idempotency records. A schema that has them, from the module's own migration, keeps them; the
/// layout with text tenant ids becomes the one with GUIDs (ADR-0064). Public only because FluentMigrator finds exported
/// migrations.</summary>
/// <param name="history">The history table: it names the module's schema.</param>
[Migration(2026_12_27_0002, "framework: idempotency records")]
[Tags(TagBehavior.RequireAny, nameof(FrameworkTables.Idempotency))]
public sealed class M_20261227_0002_CreateIdempotencyRecords(
    IVersionTableMetaData history
) : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        var schema = history.SchemaName;
        Execute.Sql($"""
            IF OBJECT_ID(N'[{schema}].[IdempotencyRecords]') IS NULL
            BEGIN
            {IdempotencyTableScripts.CreateV2(schema)}
            END
            """);
        var tenants = ConfiguredTenantIds.Current;
        Execute.WithConnection((connection, transaction) =>
            new TenantIdConversion(connection, transaction, schema, tenants).RunOnIdempotencyRecords());
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
