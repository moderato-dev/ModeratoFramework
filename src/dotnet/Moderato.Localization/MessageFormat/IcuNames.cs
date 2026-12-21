// Shared source: compiled into Moderato.Localization (net11) and linked into Moderato.Localization.Generators
// (netstandard2.0), so generated parameters and runtime values are named identically.
namespace Moderato.Localization.MessageFormat;

/// <summary>Naming rules shared by the generator and the runtime.</summary>
internal static class IcuNames
{
    /// <summary>
    /// Placeholder name of a property: camelCase (<c>MaxAccounts</c> → <c>maxAccounts</c>, <c>ID</c> → <c>id</c>).
    /// </summary>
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

    /// <summary>
    /// Select key of an enum member: camelCase like a placeholder (<c>TooLong</c> → <c>tooLong</c>); FormatJS rejects
    /// <c>-</c> in select keys.
    /// </summary>
    public static string SelectKey(string memberName) => Placeholder(memberName);
}
