using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Moderato.Cli;

internal static class HelpText
{
    public static string Option(SchemaProperty property)
    {
        var text = new StringBuilder(property.Description);
        if (property.Enum.Count > 0)
            text.Append(CultureInfo.InvariantCulture, $" Values: {string.Join(", ", property.Enum)}.");
        if (property.Default is not null)
            text.Append(CultureInfo.InvariantCulture, $" Default: {Show(property.Default)}.");
        return text.ToString();
    }

    public static string Topic(SchemaProperty property)
    {
        var text = new StringBuilder();
        text.AppendLine(
            CultureInfo.InvariantCulture,
            $"{property.Flag ?? $"<{property.Name}> (argument)"}    \"{property.Name}\" in a --from file");
        text.AppendLine(property.Description);
        text.AppendLine(CultureInfo.InvariantCulture, $"Type: {property.Type}");
        if (property.Pattern is not null)
            text.AppendLine(CultureInfo.InvariantCulture, $"Pattern: {property.Pattern}");
        if (property.Enum.Count > 0)
        {
            text.AppendLine("Values:");
            foreach (var value in property.Enum)
                text.AppendLine(property.Title(value) is { } title ? $"  {value}: {title}" : $"  {value}");
        }

        text.AppendLine(property.Default is null ? Required(property) : $"Default: {Show(property.Default)}");
        text.AppendLine(
            CultureInfo.InvariantCulture,
            $"Ask: {property.Ask ?? "never: the default fits unless the user names a value"}");
        if (property.TemplateParameter is not null)
            text.AppendLine(CultureInfo.InvariantCulture, $"Passed on: dotnet new moderato-app {property.Flag}");
        return text.ToString();
    }

    public static string Topics(AppSchema schema)
    {
        var text = new StringBuilder();
        text.AppendLine(
            "Parameters of `moderato new` (moderato help <topic>; all of them as JSON Schema: moderato schema):");
        foreach (var property in schema.Properties.Where(p => !p.IsSchemaKeyword))
            text.AppendLine(
                CultureInfo.InvariantCulture,
                $"  {property.Flag ?? property.Name,-22}{FirstSentence(property.Description)}");
        text.AppendLine();
        text.AppendLine("Commands: new <App> (start an app; moderato new --help), schema, help [topic].");
        return text.ToString();
    }

    private static string Required(SchemaProperty property) => property.Unless is null
        ? "Default: none (required)"
        : $"Default: none (required unless {property.Unless})";

    private static string Show(JsonNode value) => value switch
    {
        JsonValue v when v.TryGetValue<string>(out var s) => s.Length == 0 ? "(empty)" : s,
        _ => value.ToJsonString(),
    };

    private static string FirstSentence(string text) =>
        text.IndexOf(". ", StringComparison.Ordinal) is var end and > 0 ? text[..(end + 1)] : text;
}
