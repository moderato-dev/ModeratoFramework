using FluentMigrator.Runner.VersionTableInfo;

namespace Moderato.Migrations;

/// <summary>A module's own migration history, <c>&lt;schema&gt;.VersionInfo</c>, so modules migrate independently. It
/// owns the schema: FluentMigrator creates the schema with the table, before the module's first migration.</summary>
/// <param name="schema">The module's schema (<c>banking</c>).</param>
/// <exception cref="ArgumentException"><paramref name="schema"/> is not a plain identifier.</exception>
public sealed class ModuleVersionTable(
    string schema
) : IVersionTableMetaData
{
    internal const string FrameworkTableName = "ModeratoVersionInfo";

    /// <inheritdoc />
    public bool OwnsSchema => true;

    /// <inheritdoc />
    public string SchemaName { get; } = Validated(schema);

    /// <inheritdoc />
    public string TableName { get; } = "VersionInfo";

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

    // The framework tables of the same schema keep a history of their own.
    internal ModuleVersionTable(string schema, string tableName)
        : this(schema) =>
        TableName = tableName;

    private static string Validated(string schema)
    {
        Migrations.SchemaName.ThrowIfNotPlain(schema, nameof(schema));
        return schema;
    }
}
