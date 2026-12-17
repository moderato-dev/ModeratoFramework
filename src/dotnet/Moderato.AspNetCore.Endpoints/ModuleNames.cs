using System.Globalization;
using System.Text;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Route and tag of a module, from its camelCase name.</summary>
internal static class ModuleNames
{
    public static string ToKebabCase(string name)
    {
        var kebab = new StringBuilder(name.Length + 4);
        foreach (var character in name)
        {
            if (char.IsUpper(character) && kebab.Length > 0)
                kebab.Append('-');
            kebab.Append(char.ToLowerInvariant(character));
        }

        return kebab.ToString();
    }

    public static string ToPascalCase(string name) =>
        name.Length == 0 ? name : char.ToUpper(name[0], CultureInfo.InvariantCulture) + name[1..];
}
