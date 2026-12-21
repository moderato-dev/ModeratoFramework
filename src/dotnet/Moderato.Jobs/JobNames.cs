using System.Text.RegularExpressions;

namespace Moderato.Jobs;

/// <summary>
/// The rule for job names and recurring job IDs: <c>&lt;module&gt;.&lt;kebab-case name&gt;</c>
/// (<c>reservations.expire-hold</c>).
/// </summary>
internal static partial class JobNames
{
    public const string Pattern = @"^[a-z][a-zA-Z0-9]*\.[a-z0-9]+(?:-[a-z0-9]+)*$";

    public static void EnsureValid(string name, string paramName)
    {
        ArgumentNullException.ThrowIfNull(name, paramName);
        if (!PatternRegex().IsMatch(name))
        {
            throw new ArgumentException(
                $"'{name}' is not '<module>.<kebab-case-name>' (reservations.expire-hold): pattern {Pattern}.",
                paramName);
        }
    }

    public static void EnsureInModule(string name, string moduleName, string paramName)
    {
        EnsureValid(name, paramName);
        if (!string.Equals(ModuleOf(name), moduleName, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"'{name}' must start with the name of its module: '{moduleName}.'.",
                paramName);
        }
    }

    public static string ModuleOf(string name)
    {
        var dot = name.IndexOf('.', StringComparison.Ordinal);
        return dot < 0 ? string.Empty : name[..dot];
    }

    // \z instead of $: $ also matches before a trailing newline.
    [GeneratedRegex(@"^[a-z][a-zA-Z0-9]*\.[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex PatternRegex();
}
