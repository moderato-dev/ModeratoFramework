using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Moderato.Localization.MessageFormat;

namespace Moderato.Localization.Catalog;

/// <summary>Looks up and formats translations; reports each missing key and each invalid translation once.</summary>
internal sealed class Translator(
    Lazy<MessageCatalog> catalog,
    ILogger logger
)
{
    private readonly ConcurrentDictionary<string, byte> _reportedMissing = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<MessageEntry, byte> _reportedInvalid = new();

    public static IReadOnlyDictionary<string, object?> NoArguments { get; } = new Dictionary<string, object?>(
        StringComparer.Ordinal);

    public MessageCatalog Catalog => catalog.Value;

    public LocalizedString Translate(string key, IReadOnlyDictionary<string, object?> arguments, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(key);
        var entry = Catalog.Find(key, culture);
        if (entry is null)
        {
            if (_reportedMissing.TryAdd(key, 0))
            {
                Log.MissingKey(logger, key, culture.Name);
            }

            return new LocalizedString(key, key, resourceNotFound: true);
        }

        var parsed = entry.Parsed;
        if (parsed.Message is null)
        {
            if (_reportedInvalid.TryAdd(entry, 0))
            {
                Log.InvalidMessage(
                    logger,
                    key,
                    entry.Language,
                    entry.Origin,
                    parsed.Error!.Position,
                    parsed.Error.Reason);
            }

            return new LocalizedString(key, entry.Pattern, resourceNotFound: false, entry.Origin);
        }

        return new LocalizedString(
            key,
            IcuFormatter.Format(parsed.Message, arguments, culture),
            resourceNotFound: false,
            entry.Origin);
    }

    /// <summary>
    /// <see cref="IStringLocalizer"/> arguments: one <see cref="IReadOnlyDictionary{TKey, TValue}"/> fills named
    /// placeholders; otherwise the arguments fill numbered placeholders <c>{0}</c>, <c>{1}</c>, ….
    /// </summary>
    public static IReadOnlyDictionary<string, object?> ToArguments(object[] arguments)
    {
        if (arguments is [IReadOnlyDictionary<string, object?> named])
        {
            return named;
        }

        var positional = new Dictionary<string, object?>(arguments.Length, StringComparer.Ordinal);
        for (var index = 0; index < arguments.Length; index++)
        {
            positional.Add(index.ToString(CultureInfo.InvariantCulture), arguments[index]);
        }

        return positional;
    }
}
