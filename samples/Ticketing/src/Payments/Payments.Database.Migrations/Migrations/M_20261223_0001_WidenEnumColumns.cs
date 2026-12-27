using FluentMigrator;
using Moderato.Contracts;
using Payments.Domain.Shared;

namespace Payments.Database.Migrations.Migrations;

[Migration(2026_12_23_0001, "payments: enum columns with the shared code length")]
public sealed class M_20261223_0001_WidenEnumColumns : Migration
{
    private const string SchemaName = PaymentsNames.Module;

    public override void Up()
    {
        Alter.Column("State").OnTable("Payments").InSchema(SchemaName)
            .AsAnsiString(StringLengths.Code).NotNullable();
    }

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
