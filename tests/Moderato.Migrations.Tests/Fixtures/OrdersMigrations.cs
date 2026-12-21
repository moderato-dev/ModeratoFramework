using FluentMigrator;

namespace Moderato.Migrations.Tests.Fixtures;

/// <summary>A module's migrations assembly in miniature: one migration in schema <c>orders</c>.</summary>
internal static class OrdersMigrations
{
    public const string Schema = "orders";

    public const long Version = 2026_01_01_0001;
}

[Migration(OrdersMigrations.Version, "orders: orders")]
public sealed class CreateOrders : Migration
{
    public override void Up()
    {
        // Slow on purpose: two parallel runs overlap here without the lock.
        Execute.Sql("WAITFOR DELAY '00:00:01'");
        Create.Table("Orders").InSchema(OrdersMigrations.Schema)
            .WithColumn("Id").AsInt64().NotNullable().PrimaryKey("PK_Orders");
    }

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}
