using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Migrations;

namespace Moderato.EntityFrameworkCore.Idempotency.Tests.Fixtures;

/// <summary>The storage row of the orders module's aggregate.</summary>
public sealed class OrderRow
{
    public long Id { get; set; }

    public decimal Amount { get; set; }
}

/// <summary>A business change of the store contract: one row per marker.</summary>
public sealed class NoteRow
{
    public string Marker { get; set; } = string.Empty;
}

/// <summary>
/// The orders module's DbContext: its own schema, the default string length, its rows, the outbox and the idempotency
/// records.
/// </summary>
public sealed class OrdersDbContext(
    DbContextOptions<OrdersDbContext> options
) : DbContext(options)
{
    public const string Schema = "orders";

    public const string Module = "orders";

    public DbSet<OrderRow> Orders => Set<OrderRow>();

    public DbSet<NoteRow> Notes => Set<NoteRow>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<string>().HaveMaxLength(StringLengths.Default);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.ApplyModeratoIdempotency();
        modelBuilder.Entity<OrderRow>(order =>
        {
            order.ToTable("Orders");
            order.Property(o => o.Id).ValueGeneratedNever();
            order.Property(o => o.Amount).HasPrecision(18, 2);
        });
        modelBuilder.Entity<NoteRow>(note =>
        {
            note.ToTable("Notes");
            note.HasKey(n => n.Marker);
            note.Property(n => n.Marker).HasMaxLength(100);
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

/// <summary>
/// The module tables as the module's FluentMigrator migration would create them: the packages' DDL plus its own.
/// </summary>
internal static class TestMigrations
{
    public static async Task RunAsync(string connectionString, CancellationToken cancellationToken)
    {
        await Sql.ExecuteAsync(connectionString, "CREATE SCHEMA orders;", cancellationToken);
        await Sql.ExecuteAsync(
            connectionString,
            IdempotencyTableScripts.CreateV1(OrdersDbContext.Schema),
            cancellationToken);
        await Sql.ExecuteAsync(
            connectionString,
            OutboxTableScripts.CreateV1(OrdersDbContext.Schema),
            cancellationToken);
        await Sql.ExecuteAsync(connectionString, """
            CREATE TABLE orders.Orders (Id bigint NOT NULL PRIMARY KEY, Amount decimal(18, 2) NOT NULL);
            CREATE TABLE orders.Notes (Marker nvarchar(100) NOT NULL PRIMARY KEY);
            """, cancellationToken);
    }
}
