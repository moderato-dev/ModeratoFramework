using FluentMigrator.Runner.VersionTableInfo;
using Reservations.Domain.Shared;

namespace Reservations.Infrastructure.Database.Migrations;

/// <summary>The module's own migration history, <c>reservations.VersionInfo</c>: modules migrate independently.</summary>
internal sealed class ReservationsVersionTable : IVersionTableMetaData
{
    public bool OwnsSchema => true;

    public string SchemaName => ReservationsNames.Schema;

    public string TableName => "VersionInfo";

    public string ColumnName => "Version";

    public string DescriptionColumnName => "Description";

    public string UniqueIndexName => "UC_Version";

    public string AppliedOnColumnName => "AppliedOn";

    public bool CreateWithPrimaryKey => false;
}
