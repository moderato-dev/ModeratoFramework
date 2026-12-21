using System.Text.Json.Nodes;

namespace Moderato.Cli;

/// <summary>
/// Completes the given answers (file + flags) in schema order: asked for when a prompter is given, else the default.
/// </summary>
internal static class Answers
{
    public static JsonObject Resolve(AppSchema schema, JsonObject given, Prompter? prompter)
    {
        var resolved = new JsonObject();
        foreach (var property in schema.Properties.Where(p => !p.IsSchemaKeyword))
        {
            var value = given[property.Name]?.DeepClone();
            if (value is null && prompter is not null && property.Ask is not null)
                value = prompter.Ask(property);
            value ??= property.Default?.DeepClone();
            if (value is not null)
                resolved[property.Name] = value;
        }

        return resolved;
    }
}

/// <summary>
/// Asks a person for one value at a time; an empty line takes the default, an invalid answer is asked again.
/// </summary>
internal sealed class Prompter(
    TextReader input,
    TextWriter output
)
{
    public JsonNode Ask(SchemaProperty property)
    {
        output.WriteLine();
        output.WriteLine(property.Description);
        while (true)
        {
            output.Write(Question(property));
            var line = input.ReadLine()?.Trim();
            if (line is null)
            {
                return property.Default?.DeepClone()
                    ?? throw new InvalidOperationException(
                        $"{property.Name}: required, and the input ended before it was given.");
            }

            if (line.Length == 0 && property.Default is not null)
                return property.Default.DeepClone();

            JsonNode? value = property.Type == "boolean" ? YesNo(line) : JsonValue.Create(line);
            if (property.Problem(value) is not { } problem)
                return value!;

            output.WriteLine($"{property.Name}: {problem}");
        }
    }

    private static string Question(SchemaProperty property)
    {
        var choices = property.Type == "boolean"
            ? " [y/n]"
            : property.Enum.Count > 0 ? $" [{string.Join(" | ", property.Enum)}]" : "";
        var fallback = property.Default switch
        {
            null => "",
            JsonValue v when v.TryGetValue<bool>(out var b) => $" (default: {(b ? "y" : "n")})",
            var d when (string?)d is { Length: > 0 } text => $" (default: {text})",
            _ => " (Enter: skip)",
        };
        return $"{property.Name}{choices}{fallback}: ";
    }

    private static JsonValue? YesNo(string line) => line.ToUpperInvariant() switch
    {
        "Y" or "YES" or "TRUE" => JsonValue.Create(true),
        "N" or "NO" or "FALSE" => JsonValue.Create(false),
        _ => null,
    };
}
