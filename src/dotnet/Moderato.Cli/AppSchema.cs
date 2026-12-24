using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Moderato.Cli;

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

    public SchemaProperty? Find(string topic) =>
        Properties.FirstOrDefault(
            p => p.Name == topic || (p.Flag is not null && (p.Flag == topic || p.Flag[2..] == topic)));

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

        if ((string?)answers["tenantResolvers"] is { } resolvers && resolvers.Split(',').Contains("session")
            && ((string?)answers["auth"] == "none" || (string?)answers["apiAuth"] == "bearer"))
            problems.Add("tenantResolvers: 'session' needs the cookie BFF (not --auth none or --api-auth bearer)");

        if (isComplete)
            problems.AddRange(Required.Where(r => answers[r] is null).Select(r => $"{r}: required{Find(r)!.Pass()}"));
        return problems;
    }
}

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
    bool IsUniqueList,
    IReadOnlyList<string> Examples
)
{
    public string? Flag => Name is "name" || IsSchemaKeyword ? null : $"--{Kebab(Name)}";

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
        (bool?)node["x-unique-list"] ?? false,
        node["examples"]?.AsArray().Select(v => (string)v!).ToArray() ?? []);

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

    public string Pass() => Flag is null
        ? ""
        : Enum.Count > 0
            ? $"; pass {Flag} {string.Join('|', Enum)}"
            : Examples.Count > 0 ? $"; pass {Flag}, such as {string.Join(" or ", Examples)}" : "";

    public string? Title(string value) => EnumTitles.GetValueOrDefault(value);

    private static string Kebab(string name) =>
        string.Concat(name.Select((c, i) => char.IsUpper(c)
            ? (i == 0 ? "" : "-") + char.ToLower(c, CultureInfo.InvariantCulture)
            : c.ToString()));
}
