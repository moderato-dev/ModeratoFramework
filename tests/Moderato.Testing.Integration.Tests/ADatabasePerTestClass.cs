using Moderato.Testing.Integration.Tests.Fixtures;

namespace Moderato.Testing.Integration.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ADatabasePerTestClass(
    MigratedDatabase fixture
) : IClassFixture<MigratedDatabase>
{
    private string ConnectionString => fixture.Database.ConnectionString;

    [Fact]
    public void Is_named_after_the_test_class() =>
        Assert.StartsWith(
            $"{TestDatabase.NamePrefix}{nameof(ADatabasePerTestClass)}_",
            fixture.Database.Name,
            StringComparison.Ordinal);

    [Fact]
    public async Task Is_what_its_connection_string_points_at() =>
        Assert.Equal(fixture.Database.Name, await Sql.ScalarAsync<string>(ConnectionString, "SELECT DB_NAME()"));

    [Fact]
    public async Task Is_migrated_before_the_first_test()
    {
        Assert.Equal(4, await Sql.ScalarAsync<int>(ConnectionString,
            "SELECT COUNT(*) FROM sys.tables WHERE name IN ('Greetings', 'Countries', 'Customers', 'Orders')"));
        Assert.Equal(1, await Sql.ScalarAsync<int>(ConnectionString, "SELECT COUNT(*) FROM dbo.Countries"));
    }

    [Fact]
    public async Task Reset_deletes_every_row_despite_foreign_keys_but_keeps_the_schema_and_kept_tables()
    {
        await Sql.ExecuteAsync(ConnectionString, """
            INSERT dbo.Customers (Id, CountryCode) VALUES (1, 'BE');
            INSERT dbo.Orders (Id, CustomerId) VALUES (1, 1);
            """);

        await fixture.Database.ResetAsync(keepTables: ["dbo.Countries"], TestContext.Current.CancellationToken);

        Assert.Equal(0, await Sql.ScalarAsync<int>(
            ConnectionString,
            "SELECT (SELECT COUNT(*) FROM dbo.Customers) + (SELECT COUNT(*) FROM dbo.Orders) + (SELECT COUNT(*) FROM "
            + "dbo.Greetings)"));
        Assert.Equal(1, await Sql.ScalarAsync<int>(ConnectionString, "SELECT COUNT(*) FROM dbo.Countries"));
        Assert.Equal(
            0,
            await Sql.ScalarAsync<int>(
                ConnectionString,
                "SELECT COUNT(*) FROM sys.foreign_keys WHERE is_disabled = 1 OR is_not_trusted = 1"));
    }
}
