using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Moderato.EntityFrameworkCore.Combined.Tests.Fixtures;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.Idempotency.Abstractions;
using Moderato.Migrations;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.Combined.Tests;

/// <summary>
/// A database whose rows and waiting messages hold a readable text as the tenant id (<c>acme</c>) gets the GUIDs of the
/// configured tenants; the text is their slug from then on (ADR-0064).
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingTextTenantIds(
    EmptyDatabase database
) : IClassFixture<EmptyDatabase>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_tenant_still_sees_only_its_own_rows()
    {
        await MigrateAsync(database);

        Assert.Equal(["Acme 1", "Acme 2"], await TicketsOfAsync(TestTenants.Acme));
        Assert.Equal(["Globex 1"], await TicketsOfAsync(TestTenants.Globex));
    }

    [Fact]
    public async Task No_column_holds_the_text_and_keys_and_indexes_stay_as_they_were()
    {
        await MigrateAsync(database);

        Assert.Equal(
            ["IdempotencyRecords uniqueidentifier null", "TicketLines uniqueidentifier", "Tickets uniqueidentifier"],
            await database.ReadAsync(
                """
                SELECT CONCAT(OBJECT_NAME(object_id), ' ', TYPE_NAME(user_type_id), IIF(is_nullable = 1, ' null', ''))
                FROM sys.columns WHERE name = 'TenantId' AND OBJECT_SCHEMA_NAME(object_id) = 'ticketing' ORDER BY 1
                """));
        Assert.Equal(TicketingSchema.Indexes, await database.ReadAsync(TicketingSchema.ReadIndexes));
    }

    [Fact]
    public async Task A_waiting_message_names_the_tenant_by_its_guid_in_header_and_audit_record()
    {
        await MigrateAsync(database);

        var messages = await database.ReadAsync(
            "SELECT CONCAT(Headers, '|', CAST(Body AS varchar(max))) FROM ticketing.OutboxMessages ORDER BY Sequence");

        Assert.Equal(
            [TestTenants.Acme, TestTenants.Globex, null],
            messages.Select(message => Property(message.Split('|')[0], "tenant-id")));
        Assert.Equal(
            [TestTenants.Acme, null, null],
            messages.Select(message => Property(message.Split('|')[1], "tenantId")));
        Assert.Contains("\"name\":\"Zoë\"", await BodyTextAsync(1), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_repeated_request_still_finds_its_stored_answer()
    {
        await MigrateAsync(database);

        var expected = new IdempotencyKey(Guid.Parse(TestTenants.Acme), "user-1", "POST /tickets", "key-1").Id;

        Assert.Equal([expected], await database.ReadAsync("SELECT Id FROM ticketing.IdempotencyRecords"));
    }

    private Task<List<string>> TicketsOfAsync(string tenant)
    {
        var db = new TicketingDbContext(
            new DbContextOptionsBuilder<TicketingDbContext>().UseSqlServer(database.ConnectionString)
                .UseTenantIsolation().Options,
            new TicketingTenant(TenantId.Parse(tenant, null)));
        return db.Tickets.Select(ticket => ticket.Subject).Order().ToListAsync(Token);
    }

    private async Task<string> BodyTextAsync(long sequence)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(Token);
        await using var command = new SqlCommand(
            "SELECT Body FROM ticketing.OutboxMessages WHERE Sequence = @sequence",
            connection);
        command.Parameters.AddWithValue("@sequence", sequence);
        return System.Text.Encoding.UTF8.GetString((byte[])(await command.ExecuteScalarAsync(Token))!);
    }

    private static string? Property(string json, string name)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty(name, out var value) ? value.GetString() : null;
    }

    internal static Task MigrateAsync(EmptyDatabase database, params (string Id, string Slug)[] tenants)
    {
        if (tenants.Length == 0)
            tenants = [(TestTenants.Acme, "acme"), (TestTenants.Globex, "globex")];

        var settings = new Dictionary<string, string?> { ["ConnectionStrings:Default"] = database.ConnectionString };
        foreach (var (index, tenant) in tenants.Index())
        {
            settings[$"Moderato:MultiTenancy:Tenants:{index}:Id"] = tenant.Id;
            settings[$"Moderato:MultiTenancy:Tenants:{index}:Slug"] = tenant.Slug;
        }

        return ModeratoMigrator.MigrateAsync(
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            migrator => migrator.Add("Ticketing", (connectionString, loggerFactory) => ModuleMigrations.MigrateUp(
                connectionString,
                TicketingSchema.Name,
                typeof(TicketingSchema).Assembly,
                loggerFactory)),
            Token);
    }
}

/// <summary>A text id no configured tenant has as its slug stops the migration; nothing is changed.</summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingATextTenantIdNobodyConfigured(
    EmptyDatabase database
) : IClassFixture<EmptyDatabase>
{
    [Fact]
    public async Task Names_the_missing_tenant_and_changes_nothing()
    {
        var error = await Assert.ThrowsAnyAsync<Exception>(
            () => MigratingTextTenantIds.MigrateAsync(database, (TestTenants.Acme, "acme")));

        Assert.Contains(
            "Moderato:MultiTenancy:Tenants has no tenant with slug 'globex'",
            error.ToString(),
            StringComparison.Ordinal);
        Assert.Equal(
            ["acme", "acme", "globex"],
            await database.ReadAsync("SELECT TenantId FROM ticketing.Tickets ORDER BY 1"));
    }
}
