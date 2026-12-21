using System.Text.RegularExpressions;

namespace Moderato.Migrations;

/// <summary>A module's schema name goes into DDL unquoted by the caller: only plain identifiers pass.</summary>
internal static partial class SchemaName
{
    /// <summary>
    /// Throws unless <paramref name="schema"/> is letters, digits and underscores, not starting with a digit.
    /// </summary>
    /// <param name="schema">The schema name.</param>
    /// <param name="parameterName">The caller's parameter.</param>
    /// <exception cref="ArgumentException"><paramref name="schema"/> is not a plain identifier.</exception>
    public static void ThrowIfNotPlain(string schema, string parameterName)
    {
        if (schema is null || !IdentifierRegex().IsMatch(schema))
            throw new ArgumentException(
                $"'{schema}' is not a plain schema name (letters, digits, underscores; not starting with a digit).",
                parameterName);
    }

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierRegex();
}
