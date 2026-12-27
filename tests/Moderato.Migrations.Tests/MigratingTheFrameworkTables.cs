using System.Reflection;
using Moderato.Migrations.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Migrations.Tests;

/// <summary>
/// The framework creates and versions its own tables in the schema of each module: no module has a migration for them.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingTheFrameworkTables(
    TestSqlServer sqlServer
)
{
    private const FrameworkTables Both = FrameworkTables.Outbox | FrameworkTables.Idempotency;

    private static readonly Assembly WithoutMigrations = typeof(TestSqlServer).Assembly;

    private static readonly string[] AllTables =
        ["IdempotencyRecords", "InboxMessages", "ModeratoVersionInfo", "Orders", "OutboxMessages", "VersionInfo"];

    [Fact]
    public async Task A_new_database_gets_the_framework_tables_and_those_of_the_module()
    {
        await using var database = await CreateAsync();

        Migrate(database, Both);

        Assert.Equal(AllTables, await TablesAsync(database));
    }

    [Fact]
    public async Task A_second_run_applies_nothing()
    {
        await using var database = await CreateAsync();
        Migrate(database, Both);

        Migrate(database, Both);

        Assert.Equal(2, await CountAsync(database, "orders.ModeratoVersionInfo"));
    }

    [Fact]
    public async Task A_database_whose_module_created_them_keeps_its_tables_and_rows()
    {
        await using var database = await CreateAsync();
        Migrate(database, FrameworkTables.None);
        await Sql.ExecuteAsync(database.ConnectionString, OutboxTableScripts.CreateV1(OrdersMigrations.Schema));
        await Sql.ExecuteAsync(database.ConnectionString, IdempotencyTableScripts.CreateV2(OrdersMigrations.Schema));
        await Sql.ExecuteAsync(
            database.ConnectionString,
            "INSERT INTO orders.InboxMessages VALUES (N'orders', NEWID(), SYSDATETIMEOFFSET())");

        Migrate(database, Both);

        Assert.Equal(AllTables, await TablesAsync(database));
        Assert.Equal(1, await CountAsync(database, "orders.InboxMessages"));
        Assert.Equal(2, await CountAsync(database, "orders.ModeratoVersionInfo"));
    }

    [Fact]
    public async Task A_module_without_framework_tables_gets_none()
    {
        await using var database = await CreateAsync();

        Migrate(database, FrameworkTables.None);

        Assert.Equal(["Orders", "VersionInfo"], await TablesAsync(database));
    }

    [Fact]
    public async Task A_module_that_starts_to_use_idempotency_later_gets_its_table_then()
    {
        await using var database = await CreateAsync();
        Migrate(database, FrameworkTables.Outbox);
        Assert.DoesNotContain("IdempotencyRecords", await TablesAsync(database));

        Migrate(database, Both);

        Assert.Equal(AllTables, await TablesAsync(database));
    }

    [Fact]
    public async Task A_new_module_without_migrations_of_its_own_gets_its_framework_tables()
    {
        await using var database = await CreateAsync();

        ModuleMigrations.MigrateUp(
            database.ConnectionString,
            OrdersMigrations.Schema,
            FrameworkTables.Outbox,
            WithoutMigrations);

        Assert.Equal(["InboxMessages", "ModeratoVersionInfo", "OutboxMessages"], await TablesAsync(database));
    }

    private static void Migrate(TestDatabase database, FrameworkTables tables) => ModuleMigrations.MigrateUp(
        database.ConnectionString,
        OrdersMigrations.Schema,
        tables,
        typeof(OrdersMigrations).Assembly);

    private static async Task<string[]> TablesAsync(TestDatabase database) =>
        (await Sql.ScalarAsync<string>(
            database.ConnectionString,
            """
            SELECT STRING_AGG(CAST(name AS nvarchar(max)), ',') WITHIN GROUP (ORDER BY name)
            FROM sys.tables WHERE SCHEMA_NAME(schema_id) = 'orders'
            """)).Split(',');

    private static Task<int> CountAsync(TestDatabase database, string table) =>
        Sql.ScalarAsync<int>(database.ConnectionString, $"SELECT COUNT(*) FROM {table}");

    private async Task<TestDatabase> CreateAsync() =>
        await sqlServer.CreateDatabaseAsync(
            nameof(MigratingTheFrameworkTables),
            cancellationToken: TestContext.Current.CancellationToken);
}
