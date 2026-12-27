using FluentMigrator;
using FluentMigrator.Runner.VersionTableInfo;

namespace Moderato.Migrations.Framework.Migrations;

/// <summary>A module's outbox and inbox. A schema that has them, from the module's own migration, keeps them; waiting
/// messages with a text tenant id get the GUID (ADR-0064). Public only because FluentMigrator finds exported
/// migrations.</summary>
/// <param name="history">The history table: it names the module's schema.</param>
[Migration(2026_12_27_0001, "framework: outbox, inbox")]
[Tags(TagBehavior.RequireAny, nameof(FrameworkTables.Outbox))]
public sealed class M_20261227_0001_CreateOutbox(
    IVersionTableMetaData history
) : Migration
{
    /// <inheritdoc />
    public override void Up()
    {
        var schema = history.SchemaName;
        Execute.Sql($"""
            IF OBJECT_ID(N'[{schema}].[OutboxMessages]') IS NULL
            BEGIN
            {OutboxTableScripts.CreateV1(schema)}
            END
            """);
        var tenants = ConfiguredTenantIds.Current;
        Execute.WithConnection((connection, transaction) =>
            new TenantIdConversion(connection, transaction, schema, tenants).RunOnOutbox());
    }

    /// <inheritdoc />
    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
