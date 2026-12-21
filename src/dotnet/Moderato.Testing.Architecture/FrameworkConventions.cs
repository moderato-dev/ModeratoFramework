using System.Text.Json;
using System.Text.RegularExpressions;

namespace Moderato.Testing.Architecture;

/// <summary>Repository-level convention tests.</summary>
public static partial class FrameworkConventions
{
    private const string VersionsRule = "Framework versions match.";

    private static readonly string[] SkippedFolders = ["node_modules", "bin", "obj", "artifacts", ".git"];

    /// <summary>
    /// Rule: every Moderato version in the repository is the one of <c>global.json</c> (<c>msbuild-sdks</c> →
    /// <c>Moderato.Sdk</c>): every <c>@moderato-dev/*</c> dependency in a <c>package.json</c> (a leading <c>^</c>,
    /// <c>~</c> or <c>=</c> is ignored) and, when present, <c>.claude/settings.json</c> →
    /// <c>extraKnownMarketplaces.moderato.source.ref</c> (a leading <c>v</c> is ignored). Folders such as
    /// <c>node_modules</c> are skipped.
    /// </summary>
    /// <param name="repositoryRoot">The folder that holds <c>global.json</c>.</param>
    public static void VersionsMatch(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        var offenders = new List<string>();
        var globalJson = Path.Combine(repositoryRoot, "global.json");
        var expected = File.Exists(globalJson) ? ReadSdkVersion(globalJson) : null;
        if (expected is null)
        {
            Convention.Require(
                VersionsRule,
                ["global.json has no msbuild-sdks entry for Moderato.Sdk, so there is no version to compare with"]);
            return;
        }

        var settings = Path.Combine(repositoryRoot, ".claude", "settings.json");
        if (File.Exists(settings) && ReadMarketplaceRef(settings) is { } reference && Strip(reference) != expected)
            offenders.Add($".claude/settings.json: marketplace ref {reference}, expected {expected} (global.json)");

        foreach (var file in FindPackageJsons(repositoryRoot))
        {
            foreach (var (name, version) in ReadModeratoDependencies(file))
            {
                if (Strip(version) != expected)
                    offenders.Add(
                        $"{Path.GetRelativePath(repositoryRoot, file).Replace('\\', '/')}: {name} {version}, expected "
                        + $"{expected} (global.json)");
            }
        }

        Convention.Require(VersionsRule, offenders);
    }

    private static string? ReadSdkVersion(string file)
    {
        using var document =
            JsonDocument.Parse(
                File.ReadAllText(file),
                new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        return document.RootElement.TryGetProperty("msbuild-sdks", out var sdks) && sdks.TryGetProperty(
            "Moderato.Sdk",
            out var version)
            ? version.GetString()
            : null;
    }

    private static string? ReadMarketplaceRef(string file)
    {
        using var document =
            JsonDocument.Parse(
                File.ReadAllText(file),
                new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        var element = document.RootElement;
        foreach (var segment in new[] { "extraKnownMarketplaces", "moderato", "source", "ref" })
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(segment, out element))
                return null;
        }

        return element.GetString();
    }

    private static List<(string Name, string Version)> ReadModeratoDependencies(string file)
    {
        using var document =
            JsonDocument.Parse(
                File.ReadAllText(file),
                new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        var result = new List<(string, string)>();
        foreach (var section in new[] { "dependencies", "devDependencies", "peerDependencies" })
        {
            if (!document.RootElement.TryGetProperty(
                section,
                out var dependencies) || dependencies.ValueKind != JsonValueKind.Object)
                continue;

            foreach (var dependency in dependencies.EnumerateObject())
            {
                if (dependency.Name.StartsWith(
                    "@moderato-dev/",
                    StringComparison.Ordinal) && dependency.Value.GetString() is { } version)
                    result.Add((dependency.Name, version));
            }
        }

        return result;
    }

    private static IEnumerable<string> FindPackageJsons(string folder)
    {
        foreach (var file in Directory.EnumerateFiles(folder, "package.json"))
            yield return file;

        foreach (var child in Directory.EnumerateDirectories(folder).Where(
            child => !SkippedFolders.Contains(Path.GetFileName(child), StringComparer.Ordinal)))
        {
            foreach (var file in FindPackageJsons(child))
                yield return file;
        }
    }

    private static string Strip(string version) => LeadingMarker().Replace(version.Trim(), string.Empty);

    [GeneratedRegex("^[\\^~=v]+")]
    private static partial Regex LeadingMarker();
}
