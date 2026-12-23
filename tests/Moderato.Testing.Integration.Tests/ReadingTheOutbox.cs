using System.Text.Json;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Migrations;
using Moderato.Testing.Integration.Tests.Fixtures;

namespace Moderato.Testing.Integration.Tests;

/// <summary>
/// What a use case published is in its module's outbox until the relay sends (and deletes) it: <c>ReadOutboxAsync</c>
/// reads it with plain SQL, so a test checks the envelope before it calls <c>RelayAsync</c>.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ReadingTheOutbox(
    OutboxDatabase database
) : IClassFixture<OutboxDatabase>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_messages_of_one_type_are_read_in_the_order_they_were_published_with_headers_and_body()
    {
        await database.Database.ResetAsync(cancellationToken: Cancellation);
        await database.InsertAsync(2, "orders.order-paid.v1", """{"orderId":2}""");
        await database.InsertAsync(1, "orders.order-paid.v1", """{"orderId":1}""");
        await database.InsertAsync(3, "orders.order-shipped.v1", """{"orderId":1}""");

        var messages = await database.Database.ReadOutboxAsync("orders", "orders.order-paid.v1", Cancellation);

        Assert.Equal([1, 2], messages.Select(message => message.Body.GetProperty("orderId").GetInt32()));
        Assert.All(
            messages,
            message => Assert.Equal(
                ("orders.order-paid.v1", "orders", TestTenants.Acme),
                (message.Type, message.Source, message.Headers["tenant-id"])));
    }

    [Fact]
    public async Task Without_a_type_every_message_of_the_module_is_read()
    {
        await database.Database.ResetAsync(cancellationToken: Cancellation);
        await database.InsertAsync(1, "orders.order-paid.v1", "{}");
        await database.InsertAsync(2, "orders.order-shipped.v1", "{}");

        var messages = await database.Database.ReadOutboxAsync("orders", cancellationToken: Cancellation);

        Assert.Equal(["orders.order-paid.v1", "orders.order-shipped.v1"], messages.Select(message => message.Type));
    }
}

/// <summary>A module database with the framework's outbox tables in schema <c>orders</c>.</summary>
public sealed class OutboxDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public Task InsertAsync(long sequence, string type, string body) => Sql.ExecuteAsync(Database.ConnectionString, $"""
        INSERT orders.{OutboxTables.OutboxTableName} ([Sequence], MessageId, [Type], [Source], OccurredAt, Body, Headers, FailedAttempts, RetryAt)
        VALUES ({sequence}, NEWID(), N'{type}', N'orders', SYSDATETIMEOFFSET(), CAST('{body}' AS varbinary(max)), N'{JsonSerializer.Serialize(new Dictionary<string, string> { ["tenant-id"] = TestTenants.Acme })}', 0, SYSDATETIMEOFFSET())
        """);

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await Sql.ExecuteAsync(connectionString, "EXEC('CREATE SCHEMA orders')");
        await Sql.ExecuteAsync(connectionString, OutboxTableScripts.CreateV1("orders"));
    }
}
