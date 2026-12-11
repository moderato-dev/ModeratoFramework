using Banking.Domain.Shared;
using FluentMigrator.Runner.VersionTableInfo;

namespace Banking.Infrastructure.Database.Migrations;

/// <summary>The module's own migration history, <c>banking.VersionInfo</c>: modules migrate independently.</summary>
internal sealed class BankingVersionTable : IVersionTableMetaData
{
    public bool OwnsSchema => true;

    public string SchemaName => BankingNames.Schema;

    public string TableName => "VersionInfo";

    public string ColumnName => "Version";

    public string DescriptionColumnName => "Description";

    public string UniqueIndexName => "UC_Version";

    public string AppliedOnColumnName => "AppliedOn";

    public bool CreateWithPrimaryKey => false;
}
