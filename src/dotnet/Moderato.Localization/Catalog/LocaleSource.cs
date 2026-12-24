using System.Reflection;
using System.Text.RegularExpressions;

namespace Moderato.Localization.Catalog;

internal enum LocaleSourceKind
{
    Framework,

    Module,

    Overlay,
}

internal sealed record LocaleSource(
    string Origin,
    string Language,
    Func<Stream> Open,
    LocaleSourceKind Kind
);

internal static partial class LocaleSources
{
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
