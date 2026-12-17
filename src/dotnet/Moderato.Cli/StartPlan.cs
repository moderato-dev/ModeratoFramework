using System.Text.Json.Nodes;

namespace Moderato.Cli;

/// <param name="Output">The app root (absolute).</param>
/// <param name="Version">The tool version = the framework version of the templates, packages and plugins.</param>
/// <param name="IsBuildIncluded">Install the frontend and run the first build.</param>
internal sealed record StartSettings(string Output, string Version, bool IsBuildIncluded);

/// <summary>The ordered, deterministic steps of `moderato new`: the same answers and settings give the same plan.</summary>
internal static class StartPlan
{
    /// <summary>dotnet new generates here first, so existing README/LICENSE files never block it; then the files move up.</summary>
    public const string Staging = ".moderato-new";

    /// <summary>Modules register messages, so the generated compose/servicebus-emulator.json is out of date until this test run rewrites it.</summary>
    public const string TopologyHint = "MODERATO_WRITE_EMULATOR_CONFIG=compose/servicebus-emulator.json dotnet test --project tests/<App>.ConventionTests";

    private static readonly Dictionary<string, string> TopologyEnvironment = new() { ["MODERATO_WRITE_EMULATOR_CONFIG"] = "compose/servicebus-emulator.json" };

    public static IReadOnlyList<PlanStep> Create(JsonObject answers, StartSettings settings)
    {
        var schema = AppSchema.Load();
        var name = (string)answers["name"]!;
        var localFeed = (string?)answers["localFeed"] ?? "";
        var output = settings.Output;

        List<string> install = ["new", "install", $"Moderato.Templates::{settings.Version}", "--force"];
        if (localFeed.Length > 0)
            install.AddRange(["--add-source", localFeed]);

        List<string> generate = ["new", "moderato-app", "-n", name, "-o", Staging, "--moderato-version", settings.Version];
        foreach (var property in schema.Properties.Where(p => p.TemplateParameter is not null))
        {
            var value = answers[property.Name];
            if (property.Type == "boolean" && value is not null && (bool)value)
                generate.Add(property.Flag!);
            else if (property.Type == "string" && (string?)value is { Length: > 0 } text && text != (string?)property.Default)
                generate.AddRange([property.Flag!, text]);
        }

        List<PlanStep> steps =
        [
            new RunStep("dotnet", install, output),
            new RunStep("dotnet", generate, output),
            new MoveGeneratedStep(Path.Combine(output, Staging), output),
            new WriteClaudeSettingsStep(Path.Combine(output, ".claude", "settings.json"), settings.Version),
            new FillChoicesStep(Path.Combine(output, "CLAUDE.md"), answers),
        ];
        var modules = ((string?)answers["modules"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
        var hasModules = modules.Length > 0;
        steps.InsertRange(3, modules
            .Select(module => new RunStep("dotnet", ["new", "moderato-module", "-n", module, "--app", name], output)));
        if (settings.IsBuildIncluded)
        {
            steps.Add(new RunStep("dotnet", ["build", $"{name}.slnx"], output));
            if (hasModules)
                steps.Add(new RunStep("dotnet", ["test", "--project", $"tests/{name}.ConventionTests"], output, TopologyEnvironment));
            steps.AddRange(
            [
                // CI turns on pnpm's frozen lockfile; a new app has no lock file yet.
                new RunStep("pnpm", ["install", "--no-frozen-lockfile"], output),
                new RunStep("pnpm", ["api:generate"], output),
                new RunStep("pnpm", ["build"], output),
            ]);
        }

        return steps;
    }
}

internal abstract record PlanStep
{
    /// <summary>One line for the dry run and the progress output; paths relative to the app root.</summary>
    public abstract string Describe(string root);

    protected static string Relative(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');
}

internal sealed record RunStep(string Command, IReadOnlyList<string> Arguments, string WorkingDirectory, IReadOnlyDictionary<string, string>? Environment = null) : PlanStep
{
    public override string Describe(string root) =>
        string.Join(' ', [.. (Environment ?? new Dictionary<string, string>()).Select(e => $"{e.Key}={e.Value}"), Command, .. Arguments]);
}

internal sealed record MoveGeneratedStep(string From, string To) : PlanStep
{
    public override string Describe(string root) =>
        $"move the generated files from {Relative(root, From)} into {Relative(root, To)} (an existing README or LICENSE is kept)";
}

internal sealed record WriteClaudeSettingsStep(string Path, string Version) : PlanStep
{
    public override string Describe(string root)
    {
        var at = ClaudeSettings.MarketplaceRef(Version) is { } tag ? $" at {tag}" : " (no ref: development version)";
        return $"write {Relative(root, Path)}: marketplace github {ClaudeSettings.Repository}{at}, plugin {ClaudeSettings.Plugin}";
    }
}

internal sealed record FillChoicesStep(string Path, JsonObject Answers) : PlanStep
{
    public override string Describe(string root) => $"fill the choices in {Relative(root, Path)}";
}
