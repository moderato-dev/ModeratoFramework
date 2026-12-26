using System.Globalization;

namespace Moderato.AspNetCore.Endpoints;

internal static class ModuleNames
{
    public static string ToPascalCase(string name) =>
        name.Length == 0 ? name : char.ToUpper(name[0], CultureInfo.InvariantCulture) + name[1..];
}
