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

    public bool IsRequired(SchemaProperty property) =>
        Required.Contains(property.Name) || (property.Unless is not null && property.Default is null);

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

        problems.AddRange(UserScopeProblems(answers));

        if (IsTrue(answers["mcp"]) && !IsTrue(answers["singleTenant"]) && !HasAppUsers(answers))
            problems.Add("mcp: needs the app's own users: --user-scope per-tenant with --auth fake or oidc");

        problems.AddRange(Properties
            .Where(p => !p.AppliesTo(answers) && answers[p.Name] is { } value && !JsonNode.DeepEquals(value, p.Default))
            .Select(p => $"{p.Name}: {p.UnlessReason ?? $"leave it out, {p.Unless} is true"}"));

        if (isComplete)
        {
            problems.AddRange(Properties
                .Where(p => answers[p.Name] is null && IsRequired(p) && p.AppliesTo(answers))
                .Select(p => $"{p.Name}: required{p.Pass()}"));
        }

        return problems;
    }

    private static bool IsTrue(JsonNode? answer) =>
        answer is JsonValue value && value.TryGetValue<bool>(out var isTrue) && isTrue;

    private static bool HasAppUsers(JsonObject answers) =>
        (string?)answers["userScope"] == "per-tenant" && (string?)answers["auth"] is ("fake" or "oidc")
        && (string?)answers["apiAuth"] != "bearer";

    private static IEnumerable<string> UserScopeProblems(JsonObject answers)
    {
        var (scope, auth) = ((string?)answers["userScope"], (string?)answers["auth"]);
        if (scope == "per-tenant" && (auth is "none" or "windows" || (string?)answers["apiAuth"] == "bearer"))
            yield return "userScope: 'per-tenant' needs the cookie BFF with --auth fake, oidc or local";

        if (scope == "provider" && auth == "local")
            yield return "userScope: 'provider' does not go with --auth local, whose accounts are in the app";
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
    IReadOnlyList<string> Examples,
    string? Unless,
    string? UnlessReason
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
        node["examples"]?.AsArray().Select(v => (string)v!).ToArray() ?? [],
        (string?)node["x-unless"],
        (string?)node["x-unless-reason"]);

    public bool AppliesTo(JsonObject answers) =>
        Unless is null || answers[Unless] is not JsonValue value || !value.TryGetValue<bool>(out var isOff) || !isOff;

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

    public string Pass()
    {
        if (Flag is null)
            return "";

        var alternative = Unless is null ? "" : $", or --{Kebab(Unless)}";
        if (Enum.Count > 0)
            return $"; pass {Flag} {string.Join('|', Enum)}{alternative}";

        return Examples.Count > 0
            ? $"; pass {Flag}, such as {string.Join(" or ", Examples)}{alternative}"
            : "";
    }

    public string? Title(string value) => EnumTitles.GetValueOrDefault(value);

    private static string Kebab(string name) =>
        string.Concat(name.Select((c, i) => char.IsUpper(c)
            ? (i == 0 ? "" : "-") + char.ToLower(c, CultureInfo.InvariantCulture)
            : c.ToString()));
}
