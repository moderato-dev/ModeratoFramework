using System.Text.RegularExpressions;

namespace Moderato.Migrations;

// The name goes into DDL unquoted: only plain identifiers pass.
internal static partial class SchemaName
{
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
