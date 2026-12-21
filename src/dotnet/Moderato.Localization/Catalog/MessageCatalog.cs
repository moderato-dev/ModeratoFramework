using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Moderato.Localization.MessageFormat;

namespace Moderato.Localization.Catalog;

/// <summary>One translation: the ICU pattern, parsed on first use and then cached.</summary>
internal sealed class MessageEntry(
    string key,
    string language,
    string pattern,
    string origin,
    LocaleSourceKind kind
)
{
    private IcuParseResult? _parsed;

    public string Key { get; } = key;

    public string Language { get; } = language;

    public string Pattern { get; } = pattern;

    public string Origin { get; } = origin;

    public LocaleSourceKind Kind { get; } = kind;

    /// <summary>Gets the parsed pattern (a benign race may parse twice; the result is identical).</summary>
    public IcuParseResult Parsed => _parsed ??= IcuParser.Parse(Pattern);
}

/// <summary>
/// All translations, per language, in one global key space. Lookup walks the culture chain (nl-BE → nl → base
/// language). A key defined twice by the framework packages and the modules, in any combination, is an error at first
/// use; only the overlay overrides, and it overrides everything.
/// </summary>
internal sealed class MessageCatalog
{
    private readonly Dictionary<string, Dictionary<string, MessageEntry>> _languages;
    private readonly string _baseLanguage;
    private readonly ConcurrentDictionary<string, Dictionary<string, MessageEntry>[]> _chains = new(
        StringComparer.Ordinal);

    private MessageCatalog(Dictionary<string, Dictionary<string, MessageEntry>> languages, string baseLanguage)
    {
        _languages = languages;
        _baseLanguage = baseLanguage;
    }

    public static MessageCatalog Load(IEnumerable<LocaleSource> sources, string baseLanguage, ILogger logger)
    {
        var languages = new Dictionary<string, Dictionary<string, MessageEntry>>(StringComparer.OrdinalIgnoreCase);
        foreach (var source in sources.OrderBy(source => source.Kind))
        {
            if (!languages.TryGetValue(source.Language, out var entries))
            {
                entries = new Dictionary<string, MessageEntry>(StringComparer.Ordinal);
                languages.Add(source.Language, entries);
            }

            foreach (var (key, pattern) in Read(source))
            {
                if (entries.TryGetValue(key, out var existing) && source.Kind != LocaleSourceKind.Overlay)
                {
                    throw new InvalidOperationException(
                        $"Translation key '{key}' ({source.Language}) is defined twice: in {existing.Origin} and in "
                        + $"{source.Origin}. " +
                        "Keys are global; prefix them with the module area (area.code). To reword a framework text, "
                        + "use the overlay directory.");
                }

                entries[key] = new MessageEntry(key, source.Language, pattern, source.Origin, source.Kind);
            }

            Log.LoadedLocaleFile(logger, source.Origin, source.Language);
        }

        return new MessageCatalog(languages, baseLanguage);
    }

    /// <summary>
    /// The translation for <paramref name="key"/> in the closest language of <paramref name="culture"/>.
    /// </summary>
    public MessageEntry? Find(string key, CultureInfo culture)
    {
        foreach (var entries in Chain(culture))
        {
            if (entries.TryGetValue(key, out var entry))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>The translations of the culture itself, or of its whole chain (closest language wins).</summary>
    public IEnumerable<MessageEntry> All(CultureInfo culture, bool isIncludingParents)
    {
        if (!isIncludingParents)
        {
            return _languages.TryGetValue(culture.Name, out var own) ? own.Values : [];
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        return Chain(culture).SelectMany(entries => entries.Values).Where(entry => seen.Add(entry.Key)).ToList();
    }

    private Dictionary<string, MessageEntry>[] Chain(CultureInfo culture) =>
        _chains.GetOrAdd(
            culture.Name,
            static (_, state) => state.Catalog.BuildChain(state.Culture),
            (Catalog: this, Culture: culture));

    private Dictionary<string, MessageEntry>[] BuildChain(CultureInfo culture)
    {
        var chain = new List<Dictionary<string, MessageEntry>>();
        for (var current = culture; !string.IsNullOrEmpty(current.Name); current = current.Parent)
        {
            Add(current.Name);
        }

        Add(_baseLanguage);
        return [.. chain];

        void Add(string language)
        {
            if (_languages.TryGetValue(language, out var entries) && !chain.Contains(entries))
            {
                chain.Add(entries);
            }
        }
    }

    /// <summary>A flat JSON object of strings; <c>@key</c> metadata entries (any value) are skipped.</summary>
    private static List<(string Key, string Pattern)> Read(LocaleSource source)
    {
        try
        {
            using var stream = source.Open();
            using var document = JsonDocument.Parse(
                stream,
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw Invalid(source, "the root is not an object");
            }

            var entries = new List<(string Key, string Pattern)>();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Name.StartsWith('@', StringComparison.Ordinal))
                {
                    continue;
                }

                if (property.Value.ValueKind != JsonValueKind.String)
                {
                    throw Invalid(
                        source,
                        $"the value of '{property.Name}' is not a string (keys are flat: \"area.code\": \"text\")");
                }

                entries.Add((property.Name, property.Value.GetString()!));
            }

            return entries;
        }
        catch (JsonException exception)
        {
            throw Invalid(source, exception.Message, exception);
        }
    }

    private static InvalidOperationException Invalid(LocaleSource source, string reason, Exception? inner = null) =>
        new($"Locale file {source.Origin} ({source.Language}) is not a flat JSON object of strings: {reason}", inner);
}
