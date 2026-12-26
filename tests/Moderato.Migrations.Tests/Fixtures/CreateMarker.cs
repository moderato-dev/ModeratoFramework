using FluentMigrator;

namespace Moderato.Migrations.Bff.Migrations;

/// <summary>
/// A migration in the namespace of the session store. Tagged: the runs of the other tests leave it out.
/// </summary>
[Migration(Version, "bff: marker")]
[Tags(Tag)]
public sealed class CreateMarker : Migration
{
    public const long Version = 2026_01_01_0002;
    public const string Tag = "marker";

    public override void Up() =>
        Create.Table("Marker").InSchema(BffSessionStoreMigrations.Schema)
            .WithColumn("Id").AsInt64().NotNullable().PrimaryKey("PK_Marker");

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
