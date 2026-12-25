using System.Text.RegularExpressions;
using Moderato.Localization.MessageFormat;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string AuditTextsRule = "Every audit key has a text in every locale, and the action carries every "
        + "value its text uses.";

    // The text the audit log shows when a value of the main one is absent.
    private const string ShortSuffix = ".short";

    /// <summary>Rule: every audit key the module records (<c>audit.&lt;area&gt;.&lt;action&gt;</c>) has a text in every
    /// locale, and each value that text or its <c>.short</c> variant uses is named in the class that records it. Fails
    /// when no locale is given.</summary>
    /// <typeparam name="TTexts">The texts by key.</typeparam>
    /// <param name="textsByLocale">The texts by key of each locale file, by locale (<c>en</c>, <c>nl</c>).</param>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions AuditKeysAreTranslated<TTexts>(IReadOnlyDictionary<string, TTexts> textsByLocale)
        where TTexts : IReadOnlyDictionary<string, string>
    {
        ArgumentNullException.ThrowIfNull(textsByLocale);
        var offenders = new List<string>();
        if (textsByLocale.Count == 0)
            offenders.Add("no locale was given, so nothing is translated");

        foreach (var type in TypesOf(NeedAny([.. _assemblies.All], AuditTextsRule)).GroupBy(TypeUsage.Outermost))
        {
            var strings = type.SelectMany(TypeUsage.Strings).ToHashSet(StringComparer.Ordinal);
            offenders.AddRange(
                from key in strings
                where AuditKey().IsMatch(key)
                from locale in textsByLocale
                from problem in ProblemsOf(key, locale.Value, strings)
                select $"{locale.Key}: {key} ({Describe(type.Key)}) {problem}");
        }

        Convention.Require(AuditTextsRule, offenders);
        return this;
    }

    private static IEnumerable<string> ProblemsOf(
        string key,
        IReadOnlyDictionary<string, string> texts,
        HashSet<string> names)
    {
        if (!texts.ContainsKey(key))
            yield return "has no text";

        foreach (var textKey in new[] { key, key + ShortSuffix })
        {
            if (!texts.TryGetValue(textKey, out var text))
                continue;

            var parsed = IcuParser.Parse(text);
            if (parsed.Message is not { } message)
            {
                yield return $"has an unreadable text '{textKey}': {parsed.Error?.Reason}";
                continue;
            }

            foreach (var name in message.ArgumentNames.Where(name => !names.Contains(name)))
                yield return $"does not carry {{{name}}}, which the text '{textKey}' uses";
        }
    }

    [GeneratedRegex(@"^audit(\.[a-z0-9]+(-[a-z0-9]+)*){2}$", RegexOptions.CultureInvariant)]
    private static partial Regex AuditKey();
}
