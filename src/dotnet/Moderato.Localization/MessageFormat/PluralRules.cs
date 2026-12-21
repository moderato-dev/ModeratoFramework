namespace Moderato.Localization.MessageFormat;

/// <summary>
/// CLDR plural rules for the supported languages. Cardinal: en, nl, de (and any other language) <c>one</c> = integer 1
/// without visible decimals; fr <c>one</c> = 0 ≤ n &lt; 2, <c>many</c> = a non-zero multiple of 1 000 000.
/// Ordinal: en one/two/few (1st, 2nd, 3rd, 11th…); fr one = 1; others <c>other</c> only.
/// </summary>
internal static class PluralRules
{
    /// <param name="language">Two-letter ISO language.</param>
    /// <param name="number">The absolute value as displayed (rounded to the displayed decimals).</param>
    /// <param name="visibleDecimals">Visible fraction digits (CLDR operand <c>v</c>).</param>
    /// <param name="isOrdinal"><see langword="true"/> for <c>selectordinal</c>.</param>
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
