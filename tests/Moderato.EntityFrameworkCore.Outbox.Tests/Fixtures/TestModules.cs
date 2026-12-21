using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.Migrations;

namespace Moderato.EntityFrameworkCore.Outbox.Tests.Fixtures;

/// <summary>The storage row of the orders module's aggregate.</summary>
public sealed class OrderRow
{
    public long Id { get; set; }

    public decimal Amount { get; set; }
}

/// <summary>
/// The orders module's DbContext: its own schema, the default string length, the aggregate and the outbox/inbox tables.
/// </summary>
public sealed class OrdersDbContext(
    DbContextOptions<OrdersDbContext> options
) : DbContext(options)
{
    public const string Schema = "orders";

    public DbSet<OrderRow> Orders => Set<OrderRow>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.Entity<OrderRow>(order =>
        {
            order.ToTable("Orders");
            order.Property(o => o.Id).ValueGeneratedNever();
            order.Property(o => o.Amount).HasPrecision(18, 2);
        });
    }
}

/// <summary>
/// The effect of the shipping module's handler. No unique key on <see cref="OrderId"/> on purpose: only the inbox keeps
/// a redelivered message from shipping twice.
/// </summary>
public sealed class ShipmentRow
{
    public long Id { get; set; }

    public long OrderId { get; set; }

    public decimal Amount { get; set; }
}

/// <summary>
/// The shipping module's DbContext: another schema in the same database (a module may move to its own later).
/// </summary>
public sealed class ShippingDbContext(
    DbContextOptions<ShippingDbContext> options
) : DbContext(options)
{
    public const string Schema = "shipping";

    public DbSet<ShipmentRow> Shipments => Set<ShipmentRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.Entity<ShipmentRow>(shipment =>
        {
            shipment.ToTable("Shipments");
            shipment.Property(s => s.Amount).HasPrecision(18, 2);
        });
    }
}

/// <summary>Integration event of the orders module.</summary>
public sealed record OrderPlacedIntegrationEvent(
    long OrderId,
    decimal Amount) : IIntegrationEvent<OrderPlacedIntegrationEvent>
{
    public static string MessageType => "orders.order-placed.v1";
}

/// <summary>The module tables as the modules' FluentMigrator migrations would create them.</summary>
internal static class TestMigrations
{
    public static async Task RunAsync(string connectionString, CancellationToken cancellationToken)
    {
        await Sql.ExecuteAsync(connectionString, "CREATE SCHEMA orders;", cancellationToken);
        await Sql.ExecuteAsync(connectionString, "CREATE SCHEMA shipping;", cancellationToken);
        await Sql.ExecuteAsync(
            connectionString,
            OutboxTableScripts.CreateV1(OrdersDbContext.Schema),
            cancellationToken);
        await Sql.ExecuteAsync(
            connectionString,
            OutboxTableScripts.CreateV1(ShippingDbContext.Schema),
            cancellationToken);
        await Sql.ExecuteAsync(connectionString, """
            CREATE TABLE orders.Orders (Id bigint NOT NULL PRIMARY KEY, Amount decimal(18, 2) NOT NULL);
            CREATE TABLE shipping.Shipments (Id bigint IDENTITY NOT NULL PRIMARY KEY, OrderId bigint NOT NULL, Amount decimal(18, 2) NOT NULL);
            """, cancellationToken);
    }
}
