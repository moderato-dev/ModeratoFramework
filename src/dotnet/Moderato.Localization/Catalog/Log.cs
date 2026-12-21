using Microsoft.Extensions.Logging;

namespace Moderato.Localization.Catalog;

/// <summary>Log messages of the localization runtime.</summary>
internal static partial class Log
{
    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Warning,
        Message = "Translation key '{Key}' not found (culture '{Culture}'); the key is shown instead. Add it to the "
            + "base-language file.")]
    public static partial void MissingKey(ILogger logger, string key, string culture);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Warning,
        Message = "Translation '{Key}' ({Language}) in {Origin} is not valid ICU at position {Position}: {Reason}. The "
            + "text is shown unformatted.")]
    public static partial void InvalidMessage(
        ILogger logger,
        string key,
        string language,
        string origin,
        int position,
        string reason);

    [LoggerMessage(EventId = 3, Level = LogLevel.Debug, Message = "Loaded locale file {Origin} ({Language})")]
    public static partial void LoadedLocaleFile(ILogger logger, string origin, string language);
}
