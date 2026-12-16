using FluentMigrator.Runner.VersionTableInfo;

namespace Moderato.Migrations;

/// <summary>
/// A module's own migration history, <c>&lt;schema&gt;.VersionInfo</c>, so modules migrate independently. It owns the schema:
/// FluentMigrator creates the schema with the table, before the module's first migration.
/// </summary>
/// <param name="schema">The module's schema (<c>banking</c>).</param>
public sealed class ModuleVersionTable(string schema) : IVersionTableMetaData
{
    /// <inheritdoc />
    public bool OwnsSchema => true;

    /// <inheritdoc />
    public string SchemaName { get; } = schema;

    /// <inheritdoc />
    public string TableName => "VersionInfo";

    /// <inheritdoc />
    public string ColumnName => "Version";

    /// <inheritdoc />
    public string DescriptionColumnName => "Description";

    /// <inheritdoc />
    public string UniqueIndexName => "UC_Version";

    /// <inheritdoc />
    public string AppliedOnColumnName => "AppliedOn";

    /// <inheritdoc />
    public bool CreateWithPrimaryKey => false;
}
