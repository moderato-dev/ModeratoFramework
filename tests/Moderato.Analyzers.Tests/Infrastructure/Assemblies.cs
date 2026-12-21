using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Moderato.Analyzers.Tests.Infrastructure;

/// <summary>
/// Compiles small assemblies to reference from a test compilation (stand-ins, fake packages, other modules).
/// </summary>
internal static class Assemblies
{
    public static async Task<MetadataReference> CompileAsync(
        string name,
        string source = "",
        params MetadataReference[] references)
    {
        var frameworkReferences = await Net11.ResolveAsync();
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source, Net11.ParseOptions)],
            [.. frameworkReferences, .. references],
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        if (!emitted.Success)
            throw new InvalidOperationException(
                $"{name} does not compile: {string.Join(Environment.NewLine, emitted.Diagnostics)}");

        return MetadataReference.CreateFromImage(image.ToArray());
    }
}
