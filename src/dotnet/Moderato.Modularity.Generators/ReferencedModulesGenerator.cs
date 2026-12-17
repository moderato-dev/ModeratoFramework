using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Moderato.Modularity.Generators;

/// <summary>
/// <c>builder.AddReferencedModules()</c> for a host project: emits <see cref="HintName"/> with one explicit
/// <c>builder.AddModule&lt;T&gt;()</c> per module the project references, found at compile time (ADR-0019: no runtime scanning;
/// ADR-0044). A module = a public, non-abstract, non-generic class implementing <c>IModule</c> with a public parameterless
/// constructor, in a referenced assembly; framework modules (<c>IFrameworkModule</c>) are left out: they take options
/// (<c>AddAuditModule</c>). Emits nothing in a project that does not call it.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class ReferencedModulesGenerator : IIncrementalGenerator
{
    /// <summary>The generated file.</summary>
    public const string HintName = "AppModules.g.cs";

    private const string MethodName = "AddReferencedModules";
    private const string ModularityAssembly = "Moderato.Modularity";
    private const string ModuleInterface = "Moderato.Modularity.IModule";
    private const string FrameworkModuleInterface = "Moderato.Modularity.IFrameworkModule";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var isCalled = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => IsCall(node), static (_, _) => true)
            .Collect()
            .Select(static (calls, _) => !calls.IsEmpty);

        var modules = isCalled
            .Combine(context.CompilationProvider)
            .Select(static (input, cancellationToken) => input.Left ? FindModules(input.Right, cancellationToken) : (EquatableArray<string>?)null);

        context.RegisterSourceOutput(modules, static (output, found) =>
        {
            if (found is { } names)
            {
                output.AddSource(HintName, SourceText.From(Write(names), Encoding.UTF8));
            }
        });
    }

    private static bool IsCall(SyntaxNode node) =>
        node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: MethodName }, ArgumentList.Arguments.Count: 0 };

    private static EquatableArray<string> FindModules(Compilation compilation, CancellationToken cancellationToken)
    {
        var module = compilation.GetTypeByMetadataName(ModuleInterface);
        if (module is null)
        {
            return EquatableArray<string>.Empty;
        }

        var frameworkModule = compilation.GetTypeByMetadataName(FrameworkModuleInterface);
        var names = new List<string>();
        foreach (var assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!UsesModularity(assembly))
            {
                continue;
            }

            foreach (var type in Types(assembly.GlobalNamespace))
            {
                if (IsModule(type, module, frameworkModule))
                {
                    names.Add(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
                }
            }
        }

        names.Sort(StringComparer.Ordinal);
        return new EquatableArray<string>(names);
    }

    // Only assemblies that reference Moderato.Modularity can declare a module: skips the BCL and third-party packages.
    private static bool UsesModularity(IAssemblySymbol assembly) =>
        assembly.Modules.Any(module => module.ReferencedAssemblies.Any(reference => reference.Name == ModularityAssembly));

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol @namespace)
    {
        foreach (var member in @namespace.GetMembers())
        {
            if (member is INamespaceSymbol child)
            {
                foreach (var type in Types(child))
                {
                    yield return type;
                }
            }
            else if (member is INamedTypeSymbol type)
            {
                foreach (var nested in WithNested(type))
                {
                    yield return nested;
                }
            }
        }
    }

    private static IEnumerable<INamedTypeSymbol> WithNested(INamedTypeSymbol type)
    {
        yield return type;
        foreach (var nested in type.GetTypeMembers().SelectMany(WithNested))
        {
            yield return nested;
        }
    }

    private static bool IsModule(INamedTypeSymbol type, INamedTypeSymbol module, INamedTypeSymbol? frameworkModule) =>
        type is { TypeKind: TypeKind.Class, IsAbstract: false, IsStatic: false }
        && IsPublicAndNonGeneric(type)
        && type.InstanceConstructors.Any(constructor => constructor is { Parameters.Length: 0, DeclaredAccessibility: Accessibility.Public })
        && type.AllInterfaces.Contains(module, SymbolEqualityComparer.Default)
        && (frameworkModule is null || !type.AllInterfaces.Contains(frameworkModule, SymbolEqualityComparer.Default));

    private static bool IsPublicAndNonGeneric(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility != Accessibility.Public || current.IsGenericType)
            {
                return false;
            }
        }

        return true;
    }

    private static string Write(EquatableArray<string> modules)
    {
        var source = new StringBuilder();
        source.Append("""
            // <auto-generated/>
            // Moderato.Modularity.Generators: builder.AddReferencedModules() adds every module this project references (ADR-0044).
            // Eject: copy the body of AddReferencedModules into AppModules.cs in place of the call, then edit the list by hand.
            #nullable enable

            namespace Moderato.Modularity
            {
                /// <summary>The modules this host project references, found at compile time.</summary>
                [global::System.CodeDom.Compiler.GeneratedCode("Moderato.Modularity.Generators", "1.0")]
                internal static class ReferencedModulesHostApplicationBuilderExtensions
                {
                    /// <summary>Adds every module the host project references, in name order.</summary>
                    /// <param name="builder">The host builder.</param>
                    /// <returns>The same builder.</returns>
                    public static global::Microsoft.Extensions.Hosting.IHostApplicationBuilder AddReferencedModules(this global::Microsoft.Extensions.Hosting.IHostApplicationBuilder builder)
                    {

            """);
        foreach (var module in modules)
        {
            source.Append("            builder.AddModule<").Append(module).Append(">();\n");
        }

        source.Append("""
                        return builder;
                    }
                }
            }

            """);
        return source.ToString().Replace("\r\n", "\n");
    }
}
