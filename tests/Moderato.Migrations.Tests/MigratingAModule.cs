using Moderato.Migrations.Bff.Migrations;
using Moderato.Migrations.Tests.Fixtures;

namespace Moderato.Migrations.Tests;

/// <summary>
/// Each module migrates its own schema from its own migrations assembly, with its own history
/// <c>&lt;schema&gt;.VersionInfo</c>: modules migrate independently, and a second run applies nothing.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingAModule(
    EmptyDatabase database
) : IClassFixture<EmptyDatabase>
{
    private string ConnectionString => database.Database.ConnectionString;

    [Fact]
    public async Task The_schema_its_history_and_the_tables_of_the_migrations_are_created()
    {
        ModuleMigrations.MigrateUp(
            ConnectionString,
            OrdersMigrations.Schema,
            FrameworkTables.None,
            typeof(OrdersMigrations).Assembly);

        Assert.Equal(
            1,
            await Sql.ScalarAsync<int>(
                ConnectionString,
                "SELECT COUNT(*) FROM sys.tables WHERE SCHEMA_NAME(schema_id) = 'orders' AND name = 'Orders'"));
        Assert.Equal(
            OrdersMigrations.Version,
            await Sql.ScalarAsync<long>(ConnectionString, "SELECT MAX(Version) FROM orders.VersionInfo"));
    }

    [Fact]
    public async Task A_second_run_applies_nothing()
    {
        ModuleMigrations.MigrateUp(
            ConnectionString,
            OrdersMigrations.Schema,
            FrameworkTables.None,
            typeof(OrdersMigrations).Assembly);

        ModuleMigrations.MigrateUp(
            ConnectionString,
            OrdersMigrations.Schema,
            FrameworkTables.None,
            typeof(OrdersMigrations).Assembly);

        Assert.Equal(1, await Sql.ScalarAsync<int>(ConnectionString, "SELECT COUNT(*) FROM orders.VersionInfo"));
    }

    [Fact]
    public async Task With_a_namespace_only_the_migrations_in_it_run()
    {
        ModuleMigrations.MigrateUp(
            ConnectionString,
            BffSessionStoreMigrations.Schema,
            FrameworkTables.None,
            typeof(CreateMarker).Assembly,   // also holds CreateOrders, in another namespace
            typeof(M_20261217_0001_CreateBffSessions).Namespace,
            loggerFactory: null,
            tags: [CreateMarker.Tag]);

        Assert.Equal(1, await Sql.ScalarAsync<int>(ConnectionString, "SELECT COUNT(*) FROM bff.VersionInfo"));
        Assert.Equal(
            CreateMarker.Version,
            await Sql.ScalarAsync<long>(ConnectionString, "SELECT MAX(Version) FROM bff.VersionInfo"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("orders]; DROP TABLE x; --")]
    public void A_schema_that_is_not_a_plain_identifier_is_refused(string schema) =>
        Assert.ThrowsAny<ArgumentException>(
            () => ModuleMigrations.MigrateUp(
                "Server=unused",
                schema,
                FrameworkTables.None,
                typeof(OrdersMigrations).Assembly));
}

/// <summary>The history table of one module.</summary>
public sealed class KeepingAHistoryPerModule
{
    [Fact]
    public void The_version_table_is_VersionInfo_in_the_modules_schema_which_it_owns()
    {
        var table = new ModuleVersionTable("orders");

        Assert.Equal(("orders", "VersionInfo", true), (table.SchemaName, table.TableName, table.OwnsSchema));
    }

    [Theory]
    [InlineData("")]
    [InlineData("orders]; DROP TABLE x; --")]
    public void A_schema_that_is_not_a_plain_identifier_is_refused(string schema) =>
        Assert.Throws<ArgumentException>(() => new ModuleVersionTable(schema));
}
