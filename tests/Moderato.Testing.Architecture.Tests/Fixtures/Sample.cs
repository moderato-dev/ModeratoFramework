using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Moderato.Contracts;
using Moderato.Domain;
using Moderato.Results;

namespace Moderato.Testing.Architecture.Tests.Fixtures;

/// <summary>
/// Emits small assemblies in memory and loads them, so a test can show a conforming and a violating module without
/// fixture projects. Compiled against the net11.0 reference assemblies, so their references look like a real project's
/// (System.Runtime, not System.Private.CoreLib). Moderato.Results, Domain, Contracts, Messaging.Abstractions and
/// Jobs.Abstractions are the real ones.
/// </summary>
internal sealed class Sample : IDisposable
{
    private static readonly Lazy<IReadOnlyList<MetadataReference>> FrameworkReferences = new(LoadFrameworkReferences);

    private readonly AssemblyLoadContext _context = new($"sample-{Guid.NewGuid():N}", isCollectible: true);
    private readonly Dictionary<string, (MetadataReference Reference, Assembly Assembly)> _assemblies =
        new(StringComparer.Ordinal);

    public Sample() =>
        _context.Resolving += (_, name) => name.Name is { } n && _assemblies.TryGetValue(n, out var found)
            ? found.Assembly
            : null;

    /// <summary>
    /// Emits an assembly named <paramref name="name"/> from <paramref name="source"/>; it may use every assembly added
    /// before. With <paramref name="directory"/>: written there as <c>name.dll</c> and loaded from that path (it has a
    /// location).
    /// </summary>
    public Assembly Add(string name, string source, string? directory = null)
    {
        var references = new List<MetadataReference>(FrameworkReferences.Value)
        {
            MetadataReference.CreateFromFile(typeof(DomainError).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(AggregateRoot).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(PagedResult).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Moderato.Messaging.Abstractions.IOutbox).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Moderato.Jobs.Abstractions.IJob).Assembly.Location),
        };
        references.AddRange(_assemblies.Values.Select(a => a.Reference));

        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest))],
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        if (!emitted.Success)
            throw new InvalidOperationException(
                $"Sample {name} does not "
                + $"compile:{Environment.NewLine}{string.Join(Environment.NewLine, emitted.Diagnostics)}");

        var bytes = image.ToArray();
        image.Position = 0;
        Assembly assembly;
        if (directory is null)
        {
            assembly = _context.LoadFromStream(image);
        }
        else
        {
            var path = Path.Combine(directory, $"{name}.dll");
            File.WriteAllBytes(path, bytes);
            assembly = _context.LoadFromAssemblyPath(path);
        }

        _assemblies[name] = (MetadataReference.CreateFromImage(bytes), assembly);
        return assembly;
    }

    public void Dispose() => _context.Unload();

    private static List<MetadataReference> LoadFrameworkReferences()
    {
        var directory = FindReferenceAssemblies()
            ?? throw new InvalidOperationException(
                "The net11.0 reference assemblies (Microsoft.NETCore.App.Ref 11.x) were not found in the dotnet packs "
                + "folder or the NuGet cache.");
        return [
            .. Directory.EnumerateFiles(directory, "*.dll").Select(
                file => (MetadataReference)MetadataReference.CreateFromFile(file))
        ];
    }

    private static string? FindReferenceAssemblies()
    {
        var runtime = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory());
        var packs = new[]
        {
            Path.Combine(runtime.Parent!.Parent!.Parent!.FullName, "packs", "Microsoft.NETCore.App.Ref"),
            Path.Combine(
                Environment.GetEnvironmentVariable("NUGET_PACKAGES") ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    ".nuget",
                    "packages"),
                "microsoft.netcore.app.ref"),
        };

        return packs
            .Where(Directory.Exists)
            .SelectMany(Directory.EnumerateDirectories)
            .Where(version => Path.GetFileName(version).StartsWith("11.", StringComparison.Ordinal))
            .Select(version => Path.Combine(version, "ref", "net11.0"))
            .Where(Directory.Exists)
            .OrderByDescending(path => path, StringComparer.Ordinal)
            .FirstOrDefault();
    }
}
