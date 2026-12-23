// Shared source: compiled into Moderato.Localization (net11) and linked into Moderato.Localization.Generators
// (netstandard2.0), so generated parameters and runtime values are named identically.
namespace Moderato.Localization.MessageFormat;

internal static class IcuNames
{
    public static string Placeholder(string propertyName)
    {
        if (propertyName.Length == 0 || char.IsLower(propertyName[0]))
        {
            return propertyName;
        }

        var characters = propertyName.ToCharArray();
        for (var index = 0; index < characters.Length; index++)
        {
            var isNextLower = index + 1 < characters.Length && char.IsLower(characters[index + 1]);
            if (index > 0 && isNextLower)
            {
                break;
            }

            characters[index] = char.ToLowerInvariant(characters[index]);
        }

        return new string(characters);
    }

    // FormatJS rejects "-" in select keys.
    public static string SelectKey(string memberName) => Placeholder(memberName);
}
