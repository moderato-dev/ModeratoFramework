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
}
