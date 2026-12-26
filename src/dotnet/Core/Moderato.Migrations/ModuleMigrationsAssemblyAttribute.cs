namespace Moderato.Migrations;

/// <summary>Marks a module's <c>&lt;M&gt;.Database.Migrations</c> assembly for the Migrator's generated
/// <c>migrator.AddReferencedModules()</c> (ADR-0005). <paramref name="migrations"/> is the module's static class with
/// <c>MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null)</c>.</summary>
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
