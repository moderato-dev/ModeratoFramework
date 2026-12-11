using FluentMigrator.Runner.VersionTableInfo;
using Catalog.Domain.Shared;

namespace Catalog.Infrastructure.Database.Migrations;

/// <summary>The module's own migration history, <c>catalog.VersionInfo</c>: modules migrate independently.</summary>
internal sealed class CatalogVersionTable : IVersionTableMetaData
{
    public bool OwnsSchema => true;

    public string SchemaName => CatalogNames.Schema;

    public string TableName => "VersionInfo";

    public string ColumnName => "Version";

    public string DescriptionColumnName => "Description";

    public string UniqueIndexName => "UC_Version";

    public string AppliedOnColumnName => "AppliedOn";

    public bool CreateWithPrimaryKey => false;
}
