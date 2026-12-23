using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Moderato.Auditing.Primitives;
using Moderato.Migrations;
using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Combined.Tests.Fixtures;

/// <summary>
/// The tests that need SQL Server share one <see cref="TestSqlServer"/>. A collection fixture, not an assembly fixture:
/// the fast tests of this project run without SQL Server or Docker.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

/// <summary>The orders and invoicing schemas, migrated as their FluentMigrator migrations would.</summary>
public sealed class OrdersDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    private const string AuditColumns =
        "CreatedAt datetimeoffset NOT NULL, CreatedBy nvarchar(128) NULL, ChangedAt datetimeoffset NOT NULL, ChangedBy "
        + "nvarchar(128) NULL";

    public string ConnectionString => Database.ConnectionString;

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await ExecuteAsync(connectionString, "CREATE SCHEMA orders;", cancellationToken);
        await ExecuteAsync(connectionString, OutboxTableScripts.CreateV1(OrdersDbContext.Schema), cancellationToken);
        await ExecuteAsync(connectionString, $"""
            CREATE TABLE orders.Orders (
                Id bigint IDENTITY NOT NULL PRIMARY KEY, Customer nvarchar(100) NOT NULL, Version bigint NOT NULL,
                TenantId uniqueidentifier NOT NULL, {AuditColumns});
            CREATE TABLE orders.OrderLines (
                Id bigint IDENTITY NOT NULL PRIMARY KEY, OrderId bigint NOT NULL REFERENCES orders.Orders (Id) ON DELETE CASCADE,
                Product nvarchar(100) NOT NULL, Quantity int NOT NULL, TenantId uniqueidentifier NOT NULL, {AuditColumns});
            CREATE TABLE orders.Baskets (
                Id bigint IDENTITY NOT NULL PRIMARY KEY, Customer nvarchar(100) NOT NULL, Version bigint NOT NULL,
                TenantId uniqueidentifier NOT NULL, {AuditColumns});
            CREATE TABLE orders.BasketLines (
                BasketId bigint NOT NULL REFERENCES orders.Baskets (Id) ON DELETE CASCADE, Id int IDENTITY NOT NULL,
                Product nvarchar(100) NOT NULL, Quantity int NOT NULL, TenantId uniqueidentifier NOT NULL, {AuditColumns},
                PRIMARY KEY (BasketId, Id));
            """, cancellationToken);
        await ExecuteAsync(connectionString, "CREATE SCHEMA invoicing;", cancellationToken);
        await ExecuteAsync(connectionString, OutboxTableScripts.CreateV1(InvoicingDbContext.Schema), cancellationToken);
        await ExecuteAsync(
            connectionString,
            "CREATE TABLE invoicing.Invoices (Id bigint IDENTITY NOT NULL PRIMARY KEY, Customer nvarchar(100) NOT "
            + "NULL, TenantId uniqueidentifier NOT NULL);",
            cancellationToken);
    }

    /// <summary>The orders outbox, in append order: message type and body.</summary>
    public async Task<IReadOnlyList<(string Type, string Body)>> ReadOutboxAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(
            "SELECT Type, CAST(Body AS varchar(max)) FROM orders.OutboxMessages ORDER BY Sequence",
            connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var messages = new List<(string, string)>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            messages.Add((reader.GetString(0), reader.GetString(1)));
        return messages;
    }

    /// <summary>The audit records in the orders outbox, in append order.</summary>
    public async Task<IReadOnlyList<AuditRecordedIntegrationEvent>> ReadAuditTrailAsync() =>
        [.. (await ReadOutboxAsync())
            .Where(m => m.Type == AuditRecordedIntegrationEvent.MessageTypeOf(OrdersModule.Name))
            .Select(
                m => JsonSerializer.Deserialize<AuditRecordedIntegrationEvent>(m.Body, JsonSerializerOptions.Web)!)];

    /// <summary>A scalar over plain ADO.NET: assertions do not go through the code under test.</summary>
    [SuppressMessage(
        "Security",
        "CA2100",
        Justification = "Test helper: every caller passes a constant query; values go in parameters.")]
    public async Task<T> ScalarAsync<T>(string query, params (string Name, object Value)[] parameters)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(query, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    [SuppressMessage("Security", "CA2100", Justification = "Test helper: constant DDL or the packages' DDL scripts.")]
    private static async Task ExecuteAsync(
        string connectionString,
        string statements,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(statements, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
