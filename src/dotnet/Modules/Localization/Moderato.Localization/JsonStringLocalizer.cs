using System.Globalization;
using Microsoft.Extensions.Localization;
using Moderato.Localization.Catalog;

namespace Moderato.Localization;

internal sealed class JsonStringLocalizer(
    Translator translator
) : IStringLocalizer
{
    public LocalizedString this[string name] =>
        translator.Translate(name, Translator.NoArguments, CultureInfo.CurrentUICulture);

    public LocalizedString this[string name, params object[] arguments] =>
        translator.Translate(name, Translator.ToArguments(arguments), CultureInfo.CurrentUICulture);

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
        translator.Catalog
            .All(CultureInfo.CurrentUICulture, includeParentCultures)
            .Select(entry => new LocalizedString(entry.Key, entry.Pattern, resourceNotFound: false, entry.Origin));
}
