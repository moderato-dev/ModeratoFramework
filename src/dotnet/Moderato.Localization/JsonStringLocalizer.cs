using System.Globalization;
using Microsoft.Extensions.Localization;
using Moderato.Localization.Catalog;

namespace Moderato.Localization;

/// <summary>
/// Translates in <see cref="CultureInfo.CurrentUICulture"/>. Arguments: one
/// <see cref="IReadOnlyDictionary{TKey, TValue}"/> for named placeholders, otherwise positional (<c>{0}</c>,
/// <c>{1}</c>). A missing key returns the key with <see cref="LocalizedString.ResourceNotFound"/> set.
/// </summary>
internal sealed class JsonStringLocalizer(
    Translator translator
) : IStringLocalizer
{
    public LocalizedString this[string name] =>
        translator.Translate(name, Translator.NoArguments, CultureInfo.CurrentUICulture);

    public LocalizedString this[string name, params object[] arguments] =>
        translator.Translate(name, Translator.ToArguments(arguments), CultureInfo.CurrentUICulture);

    /// <summary>
    /// The raw ICU patterns of the current UI culture (closest language wins when parents are included).
    /// </summary>
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
        translator.Catalog
            .All(CultureInfo.CurrentUICulture, includeParentCultures)
            .Select(entry => new LocalizedString(entry.Key, entry.Pattern, resourceNotFound: false, entry.Origin));
}
