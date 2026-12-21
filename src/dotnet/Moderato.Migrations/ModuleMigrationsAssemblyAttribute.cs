namespace Moderato.Migrations;

/// <summary>
/// Marks a module's <c>&lt;M&gt;.Database.Migrations</c> assembly for the Migrator's generated
/// <c>migrator.AddReferencedModules()</c> (Moderato.Modularity.Generators, ADR-0005): it adds
/// <c>migrator.Add(<paramref name="connectionStringName"/>, <paramref name="migrations"/>.MigrateUp)</c>.
/// <c>dotnet new moderato-module</c> writes it next to <c>&lt;M&gt;Migrations</c>.
/// </summary>
/// <param name="migrations">The module's static class with <c>public static void MigrateUp(string connectionString,
/// ILoggerFactory? loggerFactory = null)</c>.</param>
/// <param name="connectionStringName">The module's database (<c>&lt;M&gt;Names.ConnectionStringName</c>).</param>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
public sealed class ModuleMigrationsAssemblyAttribute(
    Type migrations,
    string connectionStringName
) : Attribute
{
    /// <summary>The module's static class with <c>MigrateUp(string, ILoggerFactory?)</c>.</summary>
    public Type Migrations { get; } = migrations;

    /// <summary>The module's database: the connection string name the Migrator resolves.</summary>
    public string ConnectionStringName { get; } = connectionStringName;
}
