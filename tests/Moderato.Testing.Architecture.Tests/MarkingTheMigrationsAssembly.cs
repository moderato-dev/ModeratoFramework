using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class MarkingTheMigrationsAssembly : IDisposable
{
    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void A_migrations_assembly_marked_with_its_own_migrations_type_conforms()
    {
        var migrations = _sample.Add("Banking.Database.Migrations", """
            [assembly: Moderato.Migrations.ModuleMigrationsAssembly(typeof(Banking.Database.Migrations.BankingMigrations), "banking")]
            namespace Moderato.Migrations { [System.AttributeUsage(System.AttributeTargets.Assembly)] public sealed class ModuleMigrationsAssemblyAttribute(System.Type migrations, string connectionStringName) : System.Attribute { } }
            namespace Banking.Database.Migrations { public static class BankingMigrations { } }
            """);

        ModuleConventions.For(module => module.Migrations(migrations)).MigrationsAssemblyIsMarked();
    }

    [Fact]
    public void A_migrations_assembly_without_the_marker_is_listed()
    {
        var migrations = _sample.Add("Banking.Database.Migrations", """
            namespace Banking.Database.Migrations { public static class BankingMigrations { } }
            """);

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Migrations(migrations)).MigrationsAssemblyIsMarked());

        Assert.Contains("Banking.Database.Migrations", message, StringComparison.Ordinal);
        Assert.Contains("ModuleMigrationsAssembly", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_marker_naming_a_migrations_type_of_another_assembly_is_listed()
    {
        var other = _sample.Add("Banking.Other", """
            namespace Banking.Other { public static class BankingMigrations { } }
            """);
        var migrations = _sample.Add("Banking.Database.Migrations", """
            [assembly: Moderato.Migrations.ModuleMigrationsAssembly(typeof(Banking.Other.BankingMigrations), "banking")]
            namespace Moderato.Migrations { [System.AttributeUsage(System.AttributeTargets.Assembly)] public sealed class ModuleMigrationsAssemblyAttribute(System.Type migrations, string connectionStringName) : System.Attribute { } }
            namespace Banking.Database.Migrations { public static class Placeholder { } }
            """);

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Migrations(migrations)).MigrationsAssemblyIsMarked());

        Assert.Contains("Banking.Other.BankingMigrations", message, StringComparison.Ordinal);
        Assert.NotNull(other);
    }

    [Fact]
    public void A_rule_without_the_migrations_assembly_is_a_configuration_error() =>
        Assert.Throws<InvalidOperationException>(() => ModuleConventions.For(_ => { }).MigrationsAssemblyIsMarked());

    private const string FluentMigratorStub =
        "namespace FluentMigrator { [System.AttributeUsage(System.AttributeTargets.Class)] public sealed class "
        + "MigrationAttribute(long version, string? description = null) : System.Attribute { } }";

    [Fact]
    public void A_migration_named_after_its_version_in_a_Migrations_folder_conforms()
    {
        var migrations = _sample.Add("Banking.Database.Migrations", $$"""
            {{FluentMigratorStub}}
            namespace Banking.Database.Migrations.Migrations { [FluentMigrator.Migration(2026_12_23_0002, "banking: tenant ids")] public sealed class M_20261223_0002_ConvertTenantIds { } }
            """);

        ModuleConventions.For(module => module.Migrations(migrations)).MigrationsAreNumbered();
    }

    [Fact]
    public void A_migration_without_the_number_in_its_name_is_listed()
    {
        var migrations = _sample.Add("Banking.Database.Migrations", $$"""
            {{FluentMigratorStub}}
            namespace Banking.Database.Migrations.Migrations { [FluentMigrator.Migration(2026_12_23_0002, "banking: tenant ids")] public sealed class ConvertTenantIds { } }
            """);

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Migrations(migrations)).MigrationsAreNumbered());

        Assert.Contains("M_20261223_0002_<Name>", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_migration_named_with_another_number_than_its_version_is_listed()
    {
        var migrations = _sample.Add("Banking.Database.Migrations", $$"""
            {{FluentMigratorStub}}
            namespace Banking.Database.Migrations.Migrations { [FluentMigrator.Migration(2026_12_23_0002, "banking: tenant ids")] public sealed class M_20261223_0001_ConvertTenantIds { } }
            """);

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Migrations(migrations)).MigrationsAreNumbered());

        Assert.Contains("M_20261223_0001_ConvertTenantIds", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_numbered_migration_outside_a_Migrations_folder_is_listed()
    {
        var migrations = _sample.Add("Banking.Database.Migrations", $$"""
            {{FluentMigratorStub}}
            namespace Banking.Database.Schema { [FluentMigrator.Migration(2026_12_23_0002, "banking: tenant ids")] public sealed class M_20261223_0002_ConvertTenantIds { } }
            """);

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Migrations(migrations)).MigrationsAreNumbered());

        Assert.Contains("Migrations folder", message, StringComparison.Ordinal);
    }
}
