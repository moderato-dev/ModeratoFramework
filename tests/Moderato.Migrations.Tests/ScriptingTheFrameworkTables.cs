namespace Moderato.Migrations.Tests;

/// <summary>The frozen DDL of the outbox and inbox, for the module's migration.</summary>
public sealed class ScriptingTheOutboxTables
{
    [Fact]
    public void Creates_the_sequence_both_tables_and_their_indexes_in_the_schema()
    {
        var script = OutboxTableScripts.CreateV1("banking");

        Assert.Contains("CREATE SEQUENCE [banking].[OutboxMessageSequence] AS bigint START WITH 1 INCREMENT BY 100;", script, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE [banking].[OutboxMessages]", script, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE [banking].[InboxMessages]", script, StringComparison.Ordinal);
        Assert.Contains("WHERE [RetryAt] IS NOT NULL", script, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("bank]ing")]
    [InlineData("1banking")]
    [InlineData("")]
    public void Rejects_a_schema_that_is_not_a_plain_identifier(string schema) =>
        Assert.Throws<ArgumentException>(() => OutboxTableScripts.CreateV1(schema));
}

/// <summary>The frozen DDL of the idempotency records, for the module's migration.</summary>
public sealed class ScriptingTheIdempotencyTable
{
    [Fact]
    public void Creates_the_table_and_its_expiry_index_in_the_schema()
    {
        var script = IdempotencyTableScripts.CreateV1("banking");

        Assert.Contains("CREATE TABLE [banking].[IdempotencyRecords]", script, StringComparison.Ordinal);
        Assert.Contains("CONSTRAINT [PK_IdempotencyRecords] PRIMARY KEY CLUSTERED ([Id])", script, StringComparison.Ordinal);
        Assert.Contains("CREATE INDEX [IX_IdempotencyRecords_ExpiresAt] ON [banking].[IdempotencyRecords] ([ExpiresAt])", script, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("banking]; DROP TABLE x; --")]
    [InlineData("1banking")]
    public void Refuses_a_schema_that_is_not_a_plain_identifier(string schema) =>
        Assert.Throws<ArgumentException>(() => IdempotencyTableScripts.CreateV1(schema));
}
