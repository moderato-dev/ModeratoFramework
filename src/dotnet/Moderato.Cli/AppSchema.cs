using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Moderato.Cli;

/// <summary>
/// The parameters of a new app: the JSON Schema shipped in the tool (moderato-app.schema.json). Flags, help, prompts
/// and the validation of answers all read it, so one file documents and checks every parameter.
/// </summary>
internal sealed class AppSchema
{
    private const string ResourceName = "moderato-app.schema.json";

    private AppSchema(string text)
    {
        Text = text;
        var root = JsonNode.Parse(text)!.AsObject();
        Properties = [.. root["properties"]!.AsObject().Select(p => SchemaProperty.From(p.Key, p.Value!.AsObject()))];
        Required = [.. root["required"]!.AsArray().Select(r => (string)r!)];
    }

    /// <summary>The schema as shipped, for `moderato schema`.</summary>
    public string Text { get; }

    public IReadOnlyList<SchemaProperty> Properties { get; }

    public IReadOnlyList<string> Required { get; }

    public static AppSchema Load()
    {
        using var stream = typeof(AppSchema).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"{ResourceName} is not embedded in the tool.");
        using var reader = new StreamReader(stream);
        return new AppSchema(reader.ReadToEnd());
    }

    /// <summary>A property by its name or its flag (with or without the dashes).</summary>
    public SchemaProperty? Find(string topic) =>
        Properties.FirstOrDefault(
            p => p.Name == topic || (p.Flag is not null && (p.Flag == topic || p.Flag[2..] == topic)));

    /// <summary>
    /// The problems of the answers, one line each (empty: valid). Checks the keywords the schema uses:
    /// additionalProperties false, type, enum, pattern and, for <paramref name="isComplete"/> answers, required.
    /// </summary>
    public IReadOnlyList<string> Validate(JsonObject answers, bool isComplete)
    {
        var problems = new List<string>();
        foreach (var (name, value) in answers)
        {
            var property = Properties.FirstOrDefault(p => p.Name == name);
            if (property is null)
                problems.Add($"unknown property '{name}'");
            else if (property.Problem(value) is { } problem)
                problems.Add($"{name}: {problem}");
        }

        if (answers["modules"] is JsonValue modules && modules.TryGetValue<string>(out var list))
        {
            var reserved = new[] { (string?)answers["name"], "Audit" };
            problems.AddRange(list.Split(',').Where(m => reserved.Contains(m)).Distinct()
                .Select(m => $"modules: '{m}' is the name of the app or a framework module"));
        }

        if (isComplete)
            problems.AddRange(Required.Where(r => answers[r] is null).Select(r => $"{r}: required{Find(r)!.Pass()}"));
        return problems;
    }
}

/// <summary>
/// One parameter: a property of the schema with its Moderato annotations (x-ask, x-template-parameter, x-enum-titles,
/// x-unique-list).
/// </summary>
internal sealed record SchemaProperty(
    string Name,
    string Type,
    string Description,
    JsonNode? Default,
    IReadOnlyList<string> Enum,
    IReadOnlyDictionary<string, string> EnumTitles,
    string? Pattern,
    string? Ask,
    string? TemplateParameter,
    bool IsUniqueList
)
{
    /// <summary>
    /// The command-line flag (--kebab-case of the name); none for the app name (an argument) and $schema.
    /// </summary>
    public string? Flag => Name is "name" || IsSchemaKeyword ? null : $"--{Kebab(Name)}";

    /// <summary>$schema: allowed in an answers file for editors, not a parameter.</summary>
    public bool IsSchemaKeyword => Name == "$schema";

    public static SchemaProperty From(string name, JsonObject node) => new(
        name,
        (string)node["type"]!,
        (string?)node["description"] ?? "",
        node["default"]?.DeepClone(),
        node["enum"]?.AsArray().Select(v => (string)v!).ToArray() ?? [],
        node["x-enum-titles"]?.AsObject().ToDictionary(t => t.Key, t => (string)t.Value!) ?? [],
        (string?)node["pattern"],
        (string?)node["x-ask"],
        (string?)node["x-template-parameter"],
        (bool?)node["x-unique-list"] ?? false);

    /// <summary>Why the value does not fit this property, or null.</summary>
    public string? Problem(JsonNode? value)
    {
        if (Type == "boolean")
            return value is JsonValue v && v.TryGetValue<bool>(out _) ? null : "expected a boolean";

        if (value is not JsonValue s || !s.TryGetValue<string>(out var text))
            return "expected a string";

        if (Enum.Count > 0 && !Enum.Contains(text))
            return $"'{text}' is not one of {string.Join(", ", Enum)}";

        if (Pattern is not null && !Regex.IsMatch(
            text,
            Pattern,
            RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1)))
            return $"'{text}' does not match {Pattern}";

        if (IsUniqueList && text.Split(',').GroupBy(item => item).FirstOrDefault(
            group => group.Count() > 1) is { } twice)
            return $"'{twice.Key}' is listed twice";

        return null;
    }

    /// <summary>
    /// How to give a missing choice ("; pass --auth fake|oidc"), or empty for a property without a flag or choices.
    /// </summary>
    public string Pass() => Flag is not null && Enum.Count > 0 ? $"; pass {Flag} {string.Join('|', Enum)}" : "";

    /// <summary>
    /// The title of an enum value for people (CLAUDE.md, help), or null for a value without one (undecided).
    /// </summary>
    public string? Title(string value) => EnumTitles.GetValueOrDefault(value);

    private static string Kebab(string name) =>
        string.Concat(name.Select((c, i) => char.IsUpper(c)
            ? (i == 0 ? "" : "-") + char.ToLower(c, CultureInfo.InvariantCulture)
            : c.ToString()));
}
