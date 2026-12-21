using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// <c>languages.json</c> (the app root) is the only list of the app's languages: every <c>locales</c> folder under
/// <c>src</c> (each module's Domain.Shared, the web app, each feature package) holds one <c>&lt;language&gt;.json</c>
/// per language, and a feature's <c>src/i18n.ts</c> loads each of them. A language added to languages.json, or a new
/// module, is written from the base language's file, to be translated (path relative to the app root):
/// <c>MODERATO_WRITE_LOCALES=1 dotnet test --project tests/ModeratoApp.ConventionTests</c>
/// The write mode also removes the files of a language that is no longer listed.
/// </summary>
public sealed partial class TranslatingIntoTheAppLanguages
{
    private const string WriteCommand = "MODERATO_WRITE_LOCALES=1 dotnet test --project "
        + "tests/ModeratoApp.ConventionTests";

    private static readonly string[] SkippedFolders = ["node_modules", "bin", "obj", "dist"];

    [Fact]
    public void Every_locales_folder_has_one_file_per_app_language_and_no_other()
    {
        var root = AppRootLocation.AppRoot();
        var languages = Languages(root);
        var isWriting = Environment.GetEnvironmentVariable("MODERATO_WRITE_LOCALES") is { Length: > 0 };
        List<string> problems = [];
        foreach (var folder in LocalesFolders(Path.Combine(root, "src")))
        {
            var present = LanguageFiles(folder);
            if (present.Count == 0)
                continue;

            var source = present.Contains(languages[0])
                ? languages[0]
                : languages.FirstOrDefault(present.Contains) ?? present.Order(StringComparer.Ordinal).First();
            foreach (var language in languages.Except(present))
            {
                var file = Path.Combine(folder, $"{language}.json");
                if (isWriting)
                    WriteFromBase(Path.Combine(folder, $"{source}.json"), file);
                else
                    problems.Add($"missing {Path.GetRelativePath(root, file)}");
            }

            foreach (var language in present.Except(languages))
            {
                var file = Path.Combine(folder, $"{language}.json");
                if (isWriting)
                    File.Delete(file);
                else
                    problems.Add($"{Path.GetRelativePath(root, file)}: '{language}' is not in languages.json");
            }

            problems.AddRange(SyncLoaders(root, folder, languages, source, isWriting));
        }

        Assert.True(
            problems.Count == 0,
            $"The locale files do not match languages.json; write them from the base language with `{WriteCommand}`, "
            + $"then translate:\n{string.Join('\n', problems)}");
    }

    /// <summary>
    /// A feature's <c>i18n.ts</c> lists one loader line per language (the web app's uses import.meta.glob: nothing to
    /// list).
    /// </summary>
    private static IEnumerable<string> SyncLoaders(
        string root,
        string folder,
        string[] languages,
        string source,
        bool isWriting)
    {
        var i18n = Path.Combine(Path.GetDirectoryName(folder)!, "i18n.ts");
        if (!File.Exists(i18n))
            yield break;

        var lines = File.ReadAllLines(i18n).ToList();
        var loaders = lines.Select((line, index) => (Match: LoaderLine().Match(line), Index: index)).Where(
            l => l.Match.Success).ToList();
        if (loaders.Count == 0)
            yield break;

        var listed = loaders.Select(l => l.Match.Groups["language"].Value).ToHashSet(StringComparer.Ordinal);
        var missing = languages.Where(language => !listed.Contains(language)).ToList();
        var extra = listed.Where(language => !languages.Contains(language)).ToList();
        if (missing.Count == 0 && extra.Count == 0)
            yield break;

        if (!isWriting)
        {
            foreach (var language in missing)
                yield return $"{Path.GetRelativePath(root, i18n)} does not load {language}.json";
            foreach (var language in extra)
                yield return $"{Path.GetRelativePath(root, i18n)} loads {language}.json: "
                    + $"'{language}' is not in languages.json";
            yield break;
        }

        var template = loaders.FirstOrDefault(
            l => l.Match.Groups["language"].Value == source).Match ?? loaders[0].Match;
        var sourceLanguage = template.Groups["language"].Value;
        var at = loaders[^1].Index + 1;
        foreach (var language in missing)
            lines.Insert(at++, LoaderKey().Replace(
                template.Value,
                $"$1{(language.Contains('-', StringComparison.Ordinal) ? $"'{language}'" : language)}:",
                1)
                .Replace($"/{sourceLanguage}.json", $"/{language}.json", StringComparison.Ordinal));
        lines.RemoveAll(
            line => LoaderLine().Match(line) is { Success: true } match && extra.Contains(
                match.Groups["language"].Value));
        File.WriteAllLines(i18n, lines);
    }

    private static IEnumerable<string> LocalesFolders(string src) =>
        Directory.EnumerateDirectories(src, "locales", SearchOption.AllDirectories)
            .Where(folder => !folder.Split(Path.DirectorySeparatorChar).Any(SkippedFolders.Contains));

    private static HashSet<string> LanguageFiles(string folder) =>
        [
            .. Directory.EnumerateFiles(folder, "*.json").Select(file => Path.GetFileNameWithoutExtension(file)).Where(
                IsLanguage)
        ];

    /// <summary>
    /// A language file is named by a language tag the platform knows: api.json or faq.json are not languages, and are
    /// never touched.
    /// </summary>
    private static bool IsLanguage(string name)
    {
        if (!LanguageTag().IsMatch(name))
            return false;

        try
        {
            _ = CultureInfo.GetCultureInfo(name, predefinedOnly: true);
            return true;
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }

    /// <summary>
    /// A new language's file: the base file without its <c>@</c> metadata keys (those belong in the base language
    /// only).
    /// </summary>
    private static void WriteFromBase(string baseFile, string file)
    {
        var json = JsonNode.Parse(File.ReadAllText(baseFile))!;
        RemoveMetadata(json);
        File.WriteAllText(
            file,
            json.ToJsonString(
                new JsonSerializerOptions {
                    WriteIndented = true,
                    IndentSize = 2,
                    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                }) + "\n");
    }

    private static void RemoveMetadata(JsonNode? node)
    {
        if (node is not JsonObject json)
            return;

        foreach (var key in json.Select(property => property.Key).Where(
            key => key.StartsWith('@', StringComparison.Ordinal)).ToList())
            json.Remove(key);
        foreach (var (_, child) in json)
            RemoveMetadata(child);
    }

    private static string[] Languages(string root)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "languages.json")));
        var languages = document.RootElement;
        return [
            languages.GetProperty("base").GetString()!,
            .. languages.GetProperty("extra").EnumerateArray().Select(language => language.GetString()!)
        ];
    }

    [GeneratedRegex("^[a-z]{2,3}(-[A-Za-z0-9]{2,8})*$")]
    private static partial Regex LanguageTag();

    [GeneratedRegex(
        """^\s*'?(?<language>[a-z]{2,3}(-[A-Za-z0-9]{2,8})*)'?: \(\) => import\('\./locales/\k<language>\.json'.*$""")]
    private static partial Regex LoaderLine();

    [GeneratedRegex("^(\\s*)'?[^:']+'?:")]
    private static partial Regex LoaderKey();
}
