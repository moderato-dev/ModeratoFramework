namespace Moderato.Localization.MessageFormat;

// CLDR plural rules; fr "many" = a non-zero multiple of 1 000 000.
internal static class PluralRules
{
    public static PluralCategory Select(string language, decimal number, int visibleDecimals, bool isOrdinal)
    {
        var integer = decimal.Truncate(number);
        return isOrdinal
            ? Ordinal(language, number, integer, visibleDecimals)
            : Cardinal(language, integer, visibleDecimals);
    }

    private static PluralCategory Cardinal(string language, decimal integer, int visibleDecimals) => language switch
    {
        "fr" when integer is 0 or 1 => PluralCategory.One,
        "fr" when visibleDecimals == 0 && integer != 0 && integer % 1_000_000 == 0 => PluralCategory.Many,
        "fr" => PluralCategory.Other,
        _ when integer == 1 && visibleDecimals == 0 => PluralCategory.One,
        _ => PluralCategory.Other,
    };

    private static PluralCategory Ordinal(string language, decimal number, decimal integer, int visibleDecimals)
    {
        if (visibleDecimals != 0 || number != integer)
        {
            return PluralCategory.Other;
        }

        var mod10 = integer % 10;
        var mod100 = integer % 100;
        return language switch
        {
            "en" when mod10 == 1 && mod100 != 11 => PluralCategory.One,
            "en" when mod10 == 2 && mod100 != 12 => PluralCategory.Two,
            "en" when mod10 == 3 && mod100 != 13 => PluralCategory.Few,
            "fr" when integer == 1 => PluralCategory.One,
            _ => PluralCategory.Other,
        };
    }
}
