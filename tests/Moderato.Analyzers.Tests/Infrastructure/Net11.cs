using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;

namespace Moderato.Analyzers.Tests.Infrastructure;

/// <summary>net11.0 reference assemblies and C# 15 (unions): the testing package ships neither.</summary>
internal static class Net11
{
    public const LanguageVersion Language = LanguageVersion.CSharp15;

    public static ReferenceAssemblies ReferenceAssemblies { get; } = new(
        "net11.0", new PackageIdentity("Microsoft.NETCore.App.Ref", "11.0.1"), Path.Combine("ref", "net11.0"));

    public static CSharpParseOptions ParseOptions { get; } = new(Language);

    private static readonly Lazy<Task<ImmutableArray<MetadataReference>>> Resolved =
        new(() => ReferenceAssemblies.ResolveAsync(LanguageNames.CSharp, CancellationToken.None));

    public static Task<ImmutableArray<MetadataReference>> ResolveAsync() => Resolved.Value;
}
