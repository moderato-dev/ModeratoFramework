using System.Reflection;
using System.Text.RegularExpressions;

namespace Moderato.Localization.Catalog;

/// <summary>Where a locale file comes from; decides who may override whom.</summary>
internal enum LocaleSourceKind
{
    /// <summary>
    /// Texts shipped with Moderato packages (e.g. <c>concurrency.conflict</c>); a module never redefines them.
    /// </summary>
    Framework,

    /// <summary>A registered module assembly; keys must be unique across modules and framework packages.</summary>
    Module,

    /// <summary>The runtime overlay directory; overrides everything.</summary>
    Overlay,
}

/// <summary>One locale file: its origin (for messages), language tag and content.</summary>
internal sealed record LocaleSource(
    string Origin,
    string Language,
    Func<Stream> Open,
    LocaleSourceKind Kind
);

/// <summary>
/// Finds locale files: embedded resources of an explicitly registered assembly, or files in the overlay directory.
/// </summary>
internal static partial class LocaleSources
{
    /// <summary>
    /// Embedded resources named <c>…locales/&lt;language&gt;.json</c> (the logical name the package props give them);
    /// also <c>….locales.&lt;language&gt;.json</c>, the SDK default name.
    /// </summary>
    public static IEnumerable<LocaleSource> FromAssembly(Assembly assembly, LocaleSourceKind kind)
    {
        var assemblyName = assembly.GetName().Name;
        foreach (var resourceName in assembly.GetManifestResourceNames().Order(StringComparer.Ordinal))
        {
            var match = ResourceName().Match(resourceName);
            if (match.Success)
            {
                yield return new LocaleSource(
                    $"{assemblyName}/{resourceName}",
                    match.Groups["language"].Value,
                    () => assembly.GetManifestResourceStream(resourceName)!,
                    kind);
            }
        }
    }

    /// <summary>
    /// Top-level <c>&lt;language&gt;.json</c> files of the overlay directory; none when it does not exist.
    /// </summary>
    public static IEnumerable<LocaleSource> FromDirectory(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            yield break;
        }

        foreach (var path in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            var language = Path.GetFileNameWithoutExtension(path);
            if (LanguageTag().IsMatch(language))
            {
                yield return new LocaleSource(path, language, () => File.OpenRead(path), LocaleSourceKind.Overlay);
            }
        }
    }

    [GeneratedRegex(
        @"(?:^|[/\\.])locales[/\\.](?<language>[A-Za-z]{2,8}(?:-[A-Za-z0-9]{1,8})*)\.json$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ResourceName();

    [GeneratedRegex("^[A-Za-z]{2,8}(?:-[A-Za-z0-9]{1,8})*$", RegexOptions.CultureInvariant)]
    private static partial Regex LanguageTag();
}
