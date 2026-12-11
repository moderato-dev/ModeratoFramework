using FluentMigrator.Runner.VersionTableInfo;
using Moderato.Modules.Audit;

namespace ModeratoApp.Host.Migrations;

/// <summary>The audit module's migration history, <c>audit.VersionInfo</c>.</summary>
internal sealed class AuditVersionTable : IVersionTableMetaData
{
    public bool OwnsSchema => true;

    public string SchemaName => AuditTables.Schema;

    public string TableName => "VersionInfo";

    public string ColumnName => "Version";

    public string DescriptionColumnName => "Description";

    public string UniqueIndexName => "UC_Version";

    public string AppliedOnColumnName => "AppliedOn";

    public bool CreateWithPrimaryKey => false;
}
