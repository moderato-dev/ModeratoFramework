using FluentMigrator.Runner.VersionTableInfo;
using Payments.Domain.Shared;

namespace Payments.Infrastructure.Database.Migrations;

/// <summary>The module's own migration history, <c>payments.VersionInfo</c>: modules migrate independently.</summary>
internal sealed class PaymentsVersionTable : IVersionTableMetaData
{
    public bool OwnsSchema => true;

    public string SchemaName => PaymentsNames.Schema;

    public string TableName => "VersionInfo";

    public string ColumnName => "Version";

    public string DescriptionColumnName => "Description";

    public string UniqueIndexName => "UC_Version";

    public string AppliedOnColumnName => "AppliedOn";

    public bool CreateWithPrimaryKey => false;
}
