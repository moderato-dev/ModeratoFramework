using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

/// <summary>
/// Migrations run in the app's Migrator, never in the host (ADR-0005): no assembly the host loads is FluentMigrator or
/// a migrations assembly, also not through a module.
/// </summary>
public sealed class KeepingMigrationsOutOfTheHost : IDisposable
{
    private readonly Sample _sample = new();

    public KeepingMigrationsOutOfTheHost() =>
        _sample.Add(
            "FluentMigrator.Abstractions",
            "namespace FluentMigrator { public abstract class MigrationBase { } }");

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void A_host_of_runtime_assemblies_only_passes()
    {
        _sample.Add(
            "Shop.Orders.Infrastructure.Database",
            "namespace Shop.Orders { public sealed class OrderRow { } }");
        var host = _sample.Add(
            "Shop.Host",
            "namespace Shop.Host { public sealed class Wiring { public Shop.Orders.OrderRow? Row { get; set; } } }");

        HostConventions.HostLoadsNoMigrations(host);
    }

    [Fact]
    public void A_host_that_reaches_migrations_through_a_module_fails_and_shows_the_path()
    {
        _sample.Add(
            "Shop.Orders.Database.Migrations",
            "namespace Shop.Orders.Database.Migrations { public sealed class CreateOrders : "
            + "FluentMigrator.MigrationBase { } }");
        _sample.Add(
            "Shop.Orders.Infrastructure.Database",
            "namespace Shop.Orders { public sealed class OrderRow { public "
            + "Shop.Orders.Database.Migrations.CreateOrders? Migration { get; set; } } }");
        var host = _sample.Add(
            "Shop.Host",
            "namespace Shop.Host { public sealed class Wiring { public Shop.Orders.OrderRow? Row { get; set; } } }");

        var message = Violations.Of(() => HostConventions.HostLoadsNoMigrations(host));

        Assert.Contains(
            "Shop.Host -> Shop.Orders.Infrastructure.Database -> Shop.Orders.Database.Migrations",
            message,
            StringComparison.Ordinal);
        Assert.Contains(
            "Shop.Orders.Database.Migrations -> FluentMigrator.Abstractions",
            message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_host_whose_deps_file_lists_a_migrations_package_fails()
    {
        var directory = Directory.CreateTempSubdirectory("moderato-host-").FullName;
        File.WriteAllText(Path.Combine(directory, "Shop.Host.deps.json"), """
            { "libraries": { "Shop.Host/1.0.0": { "type": "project" }, "FluentMigrator.Runner/8.0.1": { "type": "package" }, "Shop.Orders.Database.Migrations/1.0.0": { "type": "project" } } }
            """);
        var host = _sample.Add("Shop.Host", "namespace Shop.Host { public sealed class Wiring { } }", directory);

        var message = Violations.Of(() => HostConventions.HostLoadsNoMigrations(host));

        Assert.Contains("Shop.Host.deps.json lists FluentMigrator.Runner", message, StringComparison.Ordinal);
        Assert.Contains("Shop.Host.deps.json lists Shop.Orders.Database.Migrations", message, StringComparison.Ordinal);
    }
}
