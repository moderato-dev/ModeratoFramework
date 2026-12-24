using FluentMigrator;
using Moderato.Contracts;
using Payments.Domain.Shared;

namespace Payments.Database.Migrations;

[Migration(2026_12_23_0001, "payments: enum columns with the shared code length")]
public sealed class WidenEnumColumns : Migration
{
    private const string SchemaName = PaymentsNames.Schema;

    public override void Up()
    {
        Alter.Column("State").OnTable("Payments").InSchema(SchemaName)
            .AsAnsiString(StringLengths.Code).NotNullable();
    }

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
