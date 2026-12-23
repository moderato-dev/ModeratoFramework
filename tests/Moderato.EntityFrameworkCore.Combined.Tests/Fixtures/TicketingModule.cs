using System.Diagnostics.CodeAnalysis;
using FluentMigrator;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.Migrations;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Combined.Tests.Fixtures;

/// <summary>A database without a schema: the test runs the migrations.</summary>
public sealed class EmptyDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public string ConnectionString => Database.ConnectionString;

    [SuppressMessage("Security", "CA2100", Justification = "Test helper: every caller passes a constant query.")]
    public async Task<IReadOnlyList<string>> ReadAsync(string query)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(query, connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var rows = new List<string>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            rows.Add(reader.GetString(0));
        return rows;
    }
}

/// <summary>A module from before ADR-0064: text tenant ids, every kind of index and key on them.</summary>
public static class TicketingSchema
{
    public const string Name = "ticketing";

    public const string ReadIndexes =
        """
        SELECT CONCAT(i.name, ' ', i.type_desc COLLATE DATABASE_DEFAULT, IIF(i.is_unique = 1, ' unique', ''),
            IIF(i.is_primary_key = 1, ' pk', ''), IIF(i.is_unique_constraint = 1, ' uq', ''), ' (',
            (SELECT STRING_AGG(CONCAT(COL_NAME(c.object_id, c.column_id), IIF(c.is_descending_key = 1, ' desc', ''),
                IIF(c.is_included_column = 1, ' included', '')), ', ') WITHIN GROUP (ORDER BY c.index_column_id)
             FROM sys.index_columns c WHERE c.object_id = i.object_id AND c.index_id = i.index_id), ')',
            ' ' + i.filter_definition)
        FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id
        WHERE SCHEMA_NAME(t.schema_id) = 'ticketing' AND t.name IN ('Tickets', 'TicketLines') ORDER BY i.name
        """;

    public static readonly string[] Indexes =
    [
        "IX_Tickets_Open NONCLUSTERED (TenantId, ClosedAt desc, Subject included) ([ClosedAt] IS NULL)",
        "IX_Tickets_Subject NONCLUSTERED (Subject, TenantId included)",
        "PK_TicketLines CLUSTERED unique pk (TenantId, TicketId, Line)",
        "PK_Tickets CLUSTERED unique pk (Id)",
        "UQ_Tickets NONCLUSTERED unique uq (TenantId, Subject)",
    ];
}

[Migration(2026_01_01_0001, "ticketing: tables with text tenant ids, in use")]
public sealed class CreateTicketing : Migration
{
    public override void Up()
    {
        Execute.Sql(OutboxTableScripts.CreateV1(TicketingSchema.Name));
        Execute.Sql(IdempotencyTableScripts.CreateV1(TicketingSchema.Name));
        Execute.Sql("""
            CREATE TABLE ticketing.Tickets (
                Id int NOT NULL CONSTRAINT PK_Tickets PRIMARY KEY, Subject nvarchar(100) NOT NULL,
                ClosedAt datetimeoffset NULL, TenantId varchar(63) NOT NULL,
                CONSTRAINT UQ_Tickets UNIQUE (TenantId, Subject));
            CREATE INDEX IX_Tickets_Open ON ticketing.Tickets (TenantId, ClosedAt DESC) INCLUDE (Subject)
                WHERE ClosedAt IS NULL;
            CREATE INDEX IX_Tickets_Subject ON ticketing.Tickets (Subject) INCLUDE (TenantId);
            CREATE TABLE ticketing.TicketLines (
                TenantId varchar(63) NOT NULL, TicketId int NOT NULL, Line int NOT NULL,
                CONSTRAINT PK_TicketLines PRIMARY KEY (TenantId, TicketId, Line));
            INSERT INTO ticketing.Tickets VALUES
                (1, N'Acme 1', NULL, 'acme'), (2, N'Acme 2', SYSDATETIMEOFFSET(), 'acme'), (3, N'Globex 1', NULL, 'globex');
            INSERT INTO ticketing.TicketLines VALUES ('acme', 1, 1), ('globex', 3, 1);
            INSERT INTO ticketing.OutboxMessages
                (Sequence, MessageId, Type, Source, OccurredAt, Body, Headers, FailedAttempts)
            VALUES
                (1, NEWID(), 'ticketing.audit-recorded.v1', 'ticketing', SYSDATETIMEOFFSET(),
                 0x7B2274656E616E744964223A2261636D65222C226E616D65223A225A6FC3AB227D, '{"tenant-id":"acme"}', 0),
                (2, NEWID(), 'ticketing.opened.v1', 'ticketing', SYSDATETIMEOFFSET(),
                 CAST('{"id":3}' AS varbinary(max)), '{"user-id":"acme","tenant-id":"globex"}', 0),
                (3, NEWID(), 'ticketing.cleaned.v1', 'ticketing', SYSDATETIMEOFFSET(),
                 CAST('{}' AS varbinary(max)), '{}', 0);
            INSERT INTO ticketing.IdempotencyRecords (Id, TenantId, UserId, Endpoint, IdempotencyKey, RequestHash, ExpiresAt)
            VALUES (REPLICATE('0', 64), 'acme', 'user-1', 'POST /tickets', 'key-1', 'hash', SYSDATETIMEOFFSET());
            """);
    }

    public override void Down() =>
        throw new NotSupportedException("Migrations only go forward; restore a backup instead.");
}

[Migration(2026_12_23_0001, "ticketing: tenant ids become GUIDs")]
public sealed class ConvertTicketingTenantIds() : TenantIdMigration(TicketingSchema.Name);

public sealed class TicketRow
{
    public int Id { get; set; }

    public string Subject { get; set; } = string.Empty;
}

public sealed class TicketingTenant(
    TenantId tenantId
) : ITenantContext
{
    public TenantId? TenantId => tenantId;
}

public sealed class TicketingDbContext(
    DbContextOptions<TicketingDbContext> options,
    ITenantContext tenantContext
) : DbContext(options),
    ITenantIsolatedDbContext
{
    public DbSet<TicketRow> Tickets => Set<TicketRow>();

    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(TicketingSchema.Name);
        modelBuilder.Entity<TicketRow>(ticket =>
        {
            ticket.ToTable("Tickets");
            ticket.Property(t => t.Subject).HasMaxLength(100);
            ticket.IsTenantOwned();
        });
    }
}
