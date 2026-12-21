using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Moderato.Modularity.Generators;

/// <summary>
/// <c>migrator.AddReferencedModules()</c> for the app's Migrator: emits <see cref="HintName"/> with one
/// <c>migrator.Add("&lt;name&gt;", &lt;M&gt;Migrations.MigrateUp)</c> per referenced assembly marked
/// <c>[assembly: ModuleMigrationsAssembly(typeof(&lt;M&gt;Migrations), &lt;M&gt;Names.ConnectionStringName)]</c>, in
/// name order (ADR-0005; found at compile time like <see cref="ReferencedModulesGenerator"/>, ADR-0044). With
/// Moderato.Jobs.Hangfire referenced it also emits <see cref="HangfireHintName"/>: <c>migrator.AddHangfire()</c>, which
/// a package cannot offer without pulling FluentMigrator into the host. Emits nothing in a project without
/// <c>Moderato.Migrations</c>.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class ReferencedModuleMigrationsGenerator : IIncrementalGenerator
{
    /// <summary>The generated file.</summary>
    public const string HintName = "ReferencedModuleMigrations.g.cs";

    /// <summary>The generated <c>AddHangfire()</c>.</summary>
    public const string HangfireHintName = "HangfireMigrations.g.cs";

    /// <summary>Tracking name of the step that scans the referenced assemblies.</summary>
    internal const string ScanStep = "ScanReferencedMigrationsAssemblies";

    private const string MethodName = "AddReferencedModules";
    private const string MigrationsAssembly = "Moderato.Migrations";
    private const string MarkerAttribute = "Moderato.Migrations.ModuleMigrationsAssemblyAttribute";
    private const string MigratorBuilder = "Moderato.Migrations.MigratorBuilder";
    private const string HangfireSchema = "Moderato.Jobs.Hangfire.HangfireJobsSchema";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var isCalled = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => IsCall(node), static (_, _) => true)
            .Collect()
            .Select(static (calls, _) => !calls.IsEmpty);

        var scanned = context.CompilationProvider
            .Select(static (compilation, _) => new ReferenceSet(compilation))
            .WithComparer(ReferenceSet.Comparer.Instance)
            .Select(static (references, cancellationToken) => references.Scan(FindMigrations, cancellationToken))
            .WithTrackingName(ScanStep);

        // The host has its own AddReferencedModules(): only a project that references Moderato.Migrations is a
        // Migrator.
        var targets = context.CompilationProvider.Select(static (compilation, _) =>
            (IsMigrator: compilation.GetTypeByMetadataName(MigratorBuilder) is not null,
             HasHangfire: compilation.GetTypeByMetadataName(HangfireSchema) is not null));

        var migrations = isCalled
            .Combine(targets)
            .Combine(scanned)
            .Select(static (input, _) => input.Left.Left && input.Left.Right.IsMigrator
                ? input.Right
                : (EquatableArray<ModuleMigrations>?)null);

        context.RegisterSourceOutput(migrations, static (output, found) =>
        {
            if (found is { } modules)
            {
                output.AddSource(HintName, SourceText.From(Write(modules), Encoding.UTF8));
            }
        });

        context.RegisterSourceOutput(targets, static (output, target) =>
        {
            if (target.IsMigrator && target.HasHangfire)
            {
                output.AddSource(HangfireHintName, SourceText.From(WriteHangfire(), Encoding.UTF8));
            }
        });
    }

    // migrator.AddReferencedModules(), or the static form ReferencedModuleMigrations.AddReferencedModules(migrator).
    private static bool IsCall(SyntaxNode node) =>
        node is InvocationExpressionSyntax
        {
            Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: MethodName }
                or IdentifierNameSyntax { Identifier.ValueText: MethodName },
            ArgumentList.Arguments.Count: 0 or 1,
        };

    private static EquatableArray<ModuleMigrations> FindMigrations(
        Compilation compilation,
        CancellationToken cancellationToken)
    {
        var marker = compilation.GetTypeByMetadataName(MarkerAttribute);
        if (marker is null)
        {
            return EquatableArray<ModuleMigrations>.Empty;
        }

        var found = new List<ModuleMigrations>();
        foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!ReferenceSet.UsesAssembly(assembly, MigrationsAssembly))
            {
                continue;
            }

            foreach (var attribute in assembly.GetAttributes())
            {
                if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, marker)
                    && attribute.ConstructorArguments.Length == 2
                    && attribute.ConstructorArguments[0].Value is INamedTypeSymbol type
                    && SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, assembly)
                    && attribute.ConstructorArguments[1].Value is string connectionStringName)
                {
                    found.Add(
                        new ModuleMigrations(
                            type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                            connectionStringName));
                }
            }
        }

        found.Sort(static (x, y) => StringComparer.Ordinal.Compare(x.Type, y.Type));
        return new EquatableArray<ModuleMigrations>(found);
    }

    private static readonly string GeneratorVersion =
        typeof(ReferencedModuleMigrationsGenerator).Assembly.GetName().Version?.ToString() ?? "0.0.0.0";

    private static string Write(EquatableArray<ModuleMigrations> modules)
    {
        var source = new StringBuilder();
        source.Append("""
            // <auto-generated/>
            // Moderato.Modularity.Generators: migrator.AddReferencedModules() migrates every module whose migrations this project
            // references, marked [assembly: ModuleMigrationsAssembly(...)] (ADR-0005).
            // Eject: copy the migrator.Add(...) lines into DatabaseMigrations.cs in place of the call, then edit the list by hand.
            #nullable enable

            namespace Moderato.Migrations
            {
                [global::System.CodeDom.Compiler.GeneratedCode("Moderato.Modularity.Generators", "{Version}")]
                internal static class ReferencedModuleMigrations
                {
                    public static global::Moderato.Migrations.MigratorBuilder AddReferencedModules(this global::Moderato.Migrations.MigratorBuilder migrator)
                    {

            """);
        foreach (var module in modules)
        {
            source.Append("            migrator.Add(")
                .Append(SymbolDisplay.FormatLiteral(module.ConnectionStringName, quote: true)).Append(", ")
                .Append(module.Type).Append(".MigrateUp);\n");
        }

        source.Append("""
                        return migrator;
                    }
                }
            }

            """);
        return source.ToString().Replace("\r\n", "\n").Replace("{Version}", GeneratorVersion);
    }

    private static string WriteHangfire() =>
        """
        // <auto-generated/>
        // Moderato.Modularity.Generators: migrator.AddHangfire() installs Hangfire's schema; emitted because this Migrator
        // references Moderato.Jobs.Hangfire.
        #nullable enable

        namespace Moderato.Migrations
        {
            [global::System.CodeDom.Compiler.GeneratedCode("Moderato.Modularity.Generators", "{Version}")]
            internal static class HangfireMigrations
            {
                public static global::Moderato.Migrations.MigratorBuilder AddHangfire(this global::Moderato.Migrations.MigratorBuilder migrator, string connectionStringName = "Jobs") =>
                    migrator.Add(connectionStringName, static (connectionString, _, cancellationToken) =>
                        global::Moderato.Jobs.Hangfire.HangfireJobsSchema.InstallAsync(connectionString, cancellationToken: cancellationToken));
            }
        }

        """.Replace("\r\n", "\n").Replace("{Version}", GeneratorVersion);

    /// <summary>
    /// One marked migrations assembly: its <c>&lt;M&gt;Migrations</c> class and the module's connection string name.
    /// </summary>
    /// <remarks>No record struct: netstandard2.0 has no <c>IsExternalInit</c>.</remarks>
    private readonly struct ModuleMigrations(
        string type,
        string connectionStringName
    ) : IEquatable<ModuleMigrations>
    {
        public string Type { get; } = type;

        public string ConnectionStringName { get; } = connectionStringName;

        public bool Equals(ModuleMigrations other) =>
            string.Equals(Type, other.Type, StringComparison.Ordinal) && string.Equals(
                ConnectionStringName,
                other.ConnectionStringName,
                StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is ModuleMigrations other && Equals(other);

        public override int GetHashCode() =>
            unchecked((StringComparer.Ordinal.GetHashCode(Type) * 31) + StringComparer.Ordinal.GetHashCode(
                ConnectionStringName));
    }
}
