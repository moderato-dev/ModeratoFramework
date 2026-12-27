using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.EntityFrameworkCore.Tests;

public sealed class ConnectingAModuleToItsDatabase
{
    private const string Own = "Server=own";
    private const string Shared = "Server=shared";

    [Fact]
    public void A_module_uses_the_connection_string_with_its_name()
    {
        Assert.Equal("own", ServerOf(("catalog", Own), ("Default", Shared)));
    }

    [Fact]
    public void Settings_that_write_the_name_with_a_capital_keep_working()
    {
        Assert.Equal("own", ServerOf(("Catalog", Own), ("Default", Shared)));
    }

    [Fact]
    public void A_module_without_its_own_connection_string_uses_Default()
    {
        Assert.Equal("shared", ServerOf(("Default", Shared)));
    }

    [Fact]
    public void Without_both_the_first_DbContext_names_the_missing_connection_strings()
    {
        using var services = Services([]);

        var error = Assert.Throws<InvalidOperationException>(() => services.GetRequiredService<CatalogDbContext>());

        Assert.Equal("Connection string 'catalog' (or 'Default') is missing.", error.Message);
    }

    [Fact]
    public void The_module_adds_its_own_options()
    {
        using var services = Services(
            [("Default", Shared)],
            options => options.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

        Assert.Equal(
            QueryTrackingBehavior.NoTracking,
            services.GetRequiredService<CatalogDbContext>().ChangeTracker.QueryTrackingBehavior);
    }

    [Fact]
    public void A_name_that_is_not_camelCase_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddModuleDbContext<CatalogDbContext>(
            new ConfigurationBuilder().Build(),
            "Catalog"));
    }

    private static string ServerOf(params (string Name, string Value)[] connectionStrings)
    {
        using var services = Services(connectionStrings);
        return services.GetRequiredService<CatalogDbContext>().Database.GetDbConnection().DataSource;
    }

    private static ServiceProvider Services(
        (string Name, string Value)[] connectionStrings,
        Action<DbContextOptionsBuilder>? options = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                connectionStrings.Select(connectionString => KeyValuePair.Create(
                    ConfigurationPath.Combine("ConnectionStrings", connectionString.Name),
                    (string?)connectionString.Value)))
            .Build();
        return new ServiceCollection()
            .AddModuleDbContext<CatalogDbContext>(configuration, "catalog", options)
            .BuildServiceProvider();
    }

    private sealed class CatalogDbContext(
        DbContextOptions<CatalogDbContext> options
    ) : DbContext(options);
}
