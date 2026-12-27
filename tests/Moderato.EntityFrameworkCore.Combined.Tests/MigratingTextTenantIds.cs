using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Moderato.EntityFrameworkCore.Combined.Tests.Fixtures;
using Moderato.Idempotency.Abstractions;
using Moderato.Migrations;
using Moderato.MultiTenancy.EntityFrameworkCore;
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

    // The first migration creates and fills the tables; the second, without globex, is refused.
    internal static async Task FillAsync(EmptyDatabase database) =>
        await Assert.ThrowsAnyAsync<Exception>(() => MigrateAsync(database, (TestTenants.Acme, "acme")));

    internal static Task MigrateAsync(EmptyDatabase database, params (string Id, string Slug)[] tenants) =>
        MigrateAsync(database, FrameworkTables.None, tenants);

    internal static Task MigrateAsync(
        EmptyDatabase database,
        FrameworkTables tables,
        params (string Id, string Slug)[] tenants)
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
                tables,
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

/// <summary>A double id or slug would merge tenants for good: refused before any change.</summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingTextTenantIdsWithADoubleIdOrSlug(
    EmptyDatabase database
) : IClassFixture<EmptyDatabase>
{
    [Fact]
    public Task A_double_id_is_refused_with_its_slugs() => AssertRefusedAsync(
        $"Moderato:MultiTenancy:Tenants: id '{TestTenants.Acme}' is used by more than one tenant ('acme', 'globex')",
        (TestTenants.Acme, "acme"),
        (TestTenants.Acme.ToUpperInvariant(), "globex"));

    [Fact]
    public Task A_double_slug_is_refused() => AssertRefusedAsync(
        "Moderato:MultiTenancy:Tenants: slug 'acme' is used by more than one tenant",
        (TestTenants.Acme, "acme"),
        (TestTenants.Globex, "globex"),
        ("not-a-guid", "acme"));

    private async Task AssertRefusedAsync(string message, params (string Id, string Slug)[] tenants)
    {
        await MigratingTextTenantIds.FillAsync(database);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => MigratingTextTenantIds.MigrateAsync(database, tenants));

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
        Assert.Equal(
            ["acme", "acme", "globex"],
            await database.ReadAsync("SELECT TenantId FROM ticketing.Tickets ORDER BY 1"));
    }
}

/// <summary>An old text can already be the GUID that another old text gets: that would merge two tenants too.</summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingTwoTextTenantIdsToOneGuid(
    EmptyDatabase database
) : IClassFixture<EmptyDatabase>
{
    [Fact]
    public async Task Names_both_texts_and_changes_nothing()
    {
        await MigratingTextTenantIds.FillAsync(database);
        await database.ReadAsync($"UPDATE ticketing.Tickets SET TenantId = '{TestTenants.Globex}' WHERE Id = 1");
        const string rows = "SELECT CONCAT(Id, ' ', TenantId) FROM ticketing.Tickets ORDER BY Id";

        var error = await Assert.ThrowsAnyAsync<Exception>(() => MigratingTextTenantIds.MigrateAsync(database));

        Assert.Contains(
            $"Moderato:MultiTenancy:Tenants gives id '{TestTenants.Globex}' to more than one old text "
            + $"('{TestTenants.Globex}', 'globex')",
            error.ToString(),
            StringComparison.Ordinal);
        Assert.Equal([$"1 {TestTenants.Globex}", "2 acme", "3 globex"], await database.ReadAsync(rows));
    }
}

/// <summary>A module from before the framework created its own tables: they still have the layout with text tenant ids,
/// and the module's migration that converts the tenant ids never ran.</summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class UpgradingFrameworkTablesOfAnOlderLayout(
    EmptyDatabase database
) : IClassFixture<EmptyDatabase>
{
    private const FrameworkTables Tables = FrameworkTables.Outbox | FrameworkTables.Idempotency;

    [Fact]
    public async Task The_framework_tables_and_then_the_module_get_the_current_layout()
    {
        await MigratingTextTenantIds.FillAsync(database);

        await MigratingTextTenantIds.MigrateAsync(database, Tables);

        Assert.Equal(
            ["IdempotencyRecords uniqueidentifier", "TicketLines uniqueidentifier", "Tickets uniqueidentifier"],
            await database.ReadAsync(
                """
                SELECT CONCAT(OBJECT_NAME(object_id), ' ', TYPE_NAME(user_type_id)) FROM sys.columns
                WHERE name = 'TenantId' AND OBJECT_SCHEMA_NAME(object_id) = 'ticketing' ORDER BY 1
                """));
        Assert.Equal(
            [new IdempotencyKey(Guid.Parse(TestTenants.Acme), "user-1", "POST /tickets", "key-1").Id],
            await database.ReadAsync("SELECT Id FROM ticketing.IdempotencyRecords"));
        Assert.Equal(
            [TestTenants.Acme, TestTenants.Globex],
            await database.ReadAsync(
                """
                SELECT JSON_VALUE(Headers, '$."tenant-id"') FROM ticketing.OutboxMessages
                WHERE JSON_VALUE(Headers, '$."tenant-id"') IS NOT NULL ORDER BY Sequence
                """));
    }
}

/// <summary>The framework tables come first: a mapping the module's migration refuses must not change them.</summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class UpgradingFrameworkTablesWithTwoTextsForOneGuid(
    EmptyDatabase database
) : IClassFixture<EmptyDatabase>
{
    [Fact]
    public async Task Changes_nothing()
    {
        await MigratingTextTenantIds.FillAsync(database);
        await database.ReadAsync($"UPDATE ticketing.Tickets SET TenantId = '{TestTenants.Globex}' WHERE Id = 1");
        const string headers = "SELECT Headers FROM ticketing.OutboxMessages ORDER BY Sequence";
        var before = await database.ReadAsync(headers);

        var error = await Assert.ThrowsAnyAsync<Exception>(() => MigratingTextTenantIds.MigrateAsync(
            database,
            FrameworkTables.Outbox | FrameworkTables.Idempotency));

        Assert.Contains("to more than one old text", error.ToString(), StringComparison.Ordinal);
        Assert.Equal(before, await database.ReadAsync(headers));
        Assert.Equal(["acme"], await database.ReadAsync("SELECT TenantId FROM ticketing.IdempotencyRecords"));
    }
}
