using FluentMigrator.Runner.VersionTableInfo;
using ModeratoModule.Domain.Shared;

namespace ModeratoModule.Infrastructure.Database.Migrations;

/// <summary>The module's own migration history, <c>moderatoModule.VersionInfo</c>: modules migrate independently.</summary>
internal sealed class ModeratoModuleVersionTable : IVersionTableMetaData
{
    public bool OwnsSchema => true;

    public string SchemaName => ModeratoModuleNames.Schema;

    public string TableName => "VersionInfo";

    public string ColumnName => "Version";

    public string DescriptionColumnName => "Description";

    public string UniqueIndexName => "UC_Version";

    public string AppliedOnColumnName => "AppliedOn";

    public bool CreateWithPrimaryKey => false;
}
