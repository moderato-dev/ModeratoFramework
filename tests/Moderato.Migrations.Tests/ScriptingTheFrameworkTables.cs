namespace Moderato.Migrations.Tests;

/// <summary>The frozen DDL of the outbox and inbox, for the module's migration.</summary>
public sealed class ScriptingTheOutboxTables
{
    [Fact]
    public void Creates_the_sequence_both_tables_and_their_indexes_in_the_schema()
    {
        var script = OutboxTableScripts.CreateV1("banking");

        Assert.Contains(
            "CREATE SEQUENCE [banking].[OutboxMessageSequence] AS bigint START WITH 1 INCREMENT BY 100;",
            script,
            StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE [banking].[OutboxMessages]", script, StringComparison.Ordinal);
        Assert.Contains("CREATE TABLE [banking].[InboxMessages]", script, StringComparison.Ordinal);
        Assert.Contains("WHERE [RetryAt] IS NOT NULL", script, StringComparison.Ordinal);
    }

    [Fact]
    public void The_version_1_script_is_frozen() => Assert.Equal(
        """
        CREATE SEQUENCE [banking].[OutboxMessageSequence] AS bigint START WITH 1 INCREMENT BY 100;
        CREATE TABLE [banking].[OutboxMessages] (
            [Sequence] bigint NOT NULL,
            [MessageId] uniqueidentifier NOT NULL,
            [Type] nvarchar(200) NOT NULL,
            [Source] nvarchar(100) NOT NULL,
            [OccurredAt] datetimeoffset NOT NULL,
            [Body] varbinary(max) NOT NULL,
            [Headers] nvarchar(max) NOT NULL,
            [PartitionKey] nvarchar(200) NULL,
            [FailedAttempts] int NOT NULL,
            [LastError] nvarchar(2000) NULL,
            [RetryAt] datetimeoffset NULL,
            [LeasedUntil] datetimeoffset NULL,
            CONSTRAINT [PK_OutboxMessages] PRIMARY KEY CLUSTERED ([Sequence])
        );
        CREATE UNIQUE INDEX [IX_OutboxMessages_MessageId] ON [banking].[OutboxMessages] ([MessageId]);
        CREATE INDEX [IX_OutboxMessages_Pending] ON [banking].[OutboxMessages] ([OccurredAt], [Sequence])
            INCLUDE ([RetryAt], [LeasedUntil]) WHERE [RetryAt] IS NOT NULL;
        CREATE TABLE [banking].[InboxMessages] (
            [Subscription] nvarchar(300) NOT NULL,
            [MessageId] uniqueidentifier NOT NULL,
            [ProcessedAt] datetimeoffset NOT NULL,
            CONSTRAINT [PK_InboxMessages] PRIMARY KEY NONCLUSTERED ([Subscription], [MessageId])
        );
        CREATE CLUSTERED INDEX [IX_InboxMessages_ProcessedAt] ON [banking].[InboxMessages] ([ProcessedAt]);
        """,
        OutboxTableScripts.CreateV1("banking"));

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
        Assert.Contains(
            "CONSTRAINT [PK_IdempotencyRecords] PRIMARY KEY CLUSTERED ([Id])",
            script,
            StringComparison.Ordinal);
        Assert.Contains(
            "CREATE INDEX [IX_IdempotencyRecords_ExpiresAt] ON [banking].[IdempotencyRecords] ([ExpiresAt])",
            script,
            StringComparison.Ordinal);
    }

    [Fact]
    public void The_version_1_script_is_frozen() => Assert.Equal(
        """
        CREATE TABLE [banking].[IdempotencyRecords] (
            [Id] char(64) NOT NULL,
            [TenantId] nvarchar(64) NULL,
            [UserId] nvarchar(256) NULL,
            [Endpoint] nvarchar(450) NOT NULL,
            [IdempotencyKey] nvarchar(255) NOT NULL,
            [RequestHash] varchar(64) NOT NULL,
            [ExpiresAt] datetimeoffset NOT NULL,
            [StatusCode] int NULL,
            [ResponseHeaders] nvarchar(max) NULL,
            [ResponseBody] varbinary(max) NULL,
            CONSTRAINT [PK_IdempotencyRecords] PRIMARY KEY CLUSTERED ([Id])
        );
        CREATE INDEX [IX_IdempotencyRecords_ExpiresAt] ON [banking].[IdempotencyRecords] ([ExpiresAt]);
        """,
        IdempotencyTableScripts.CreateV1("banking"));

    [Fact]
    public void Version_2_differs_from_version_1_only_in_the_tenant_id_which_is_a_guid() => Assert.Equal(
        IdempotencyTableScripts.CreateV1("banking").Replace(
            "[TenantId] nvarchar(64) NULL",
            "[TenantId] uniqueidentifier NULL",
            StringComparison.Ordinal),
        IdempotencyTableScripts.CreateV2("banking"));

    [Theory]
    [InlineData("")]
    [InlineData("banking]; DROP TABLE x; --")]
    [InlineData("1banking")]
    public void Refuses_a_schema_that_is_not_a_plain_identifier(string schema) =>
        Assert.Throws<ArgumentException>(() => IdempotencyTableScripts.CreateV1(schema));
}
