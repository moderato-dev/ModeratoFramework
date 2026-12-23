using System.CommandLine;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Moderato.Cli;

/// <summary>What the CLI talks to; the tests give it strings, a temp folder and recorded processes.</summary>
internal sealed record CliEnvironment(
    TextReader In,
    TextWriter Out,
    TextWriter Error,
    bool IsInputRedirected,
    Func<string, string?> Variable,
    string CurrentDirectory,
    IProcessRunner Processes,
    string Version
)
{
    public static CliEnvironment FromConsole() => new(
        Console.In, Console.Out, Console.Error, Console.IsInputRedirected, Environment.GetEnvironmentVariable,
        Environment.CurrentDirectory, new ProcessRunner(), ToolVersion());

    /// <summary>The package version (= framework version), without the source revision the SDK appends.</summary>
    private static string ToolVersion() =>
        typeof(CliApp).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split(
            '+')[0]
        ?? ClaudeSettings.DevelopmentVersion;
}

/// <summary>The commands: new, schema, help. Every app parameter comes from the schema.</summary>
internal static class CliApp
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static int Run(string[] args, CliEnvironment env)
    {
        var schema = AppSchema.Load();
        var root =
            new RootCommand("Moderato: starts a new Moderato app in an empty repository (dnx Moderato.Cli new <App>).");
        root.Subcommands.Add(NewCommand(schema, env));

        var schemaCommand =
            new Command(
                "schema",
                "Prints the JSON Schema of every parameter of `new` (what to ask, defaults, allowed values).");
        schemaCommand.SetAction(_ =>
        {
            env.Out.WriteLine(schema.Text.TrimEnd());
            return 0;
        });
        root.Subcommands.Add(schemaCommand);

        var topic =
            new Argument<string?>("topic")
            {
                Description = "A parameter: its flag or its name.",
                Arity = ArgumentArity.ZeroOrOne
            };
        var helpCommand = new Command("help", "Explains the parameters of `new`, one topic at a time.") { topic };
        helpCommand.SetAction(parsed => Help(schema, parsed.GetValue(topic), env));
        root.Subcommands.Add(helpCommand);

        return root.Parse(args).Invoke(new InvocationConfiguration { Output = env.Out, Error = env.Error });
    }

    private static int Help(AppSchema schema, string? topic, CliEnvironment env)
    {
        if (topic is null)
        {
            env.Out.Write(HelpText.Topics(schema));
            return 0;
        }

        if (schema.Find(topic) is { } property)
        {
            env.Out.Write(HelpText.Topic(property));
            return 0;
        }

        env.Error.WriteLine($"No help topic '{topic}'.");
        env.Error.Write(HelpText.Topics(schema));
        return 1;
    }

    private static Command NewCommand(AppSchema schema, CliEnvironment env)
    {
        var name =
            new Argument<string?>("name")
            {
                Description = schema.Find("name")!.Description,
                Arity = ArgumentArity.ZeroOrOne
            };
        var from =
            new Option<string?>("--from")
            {
                Description = "A JSON file with the answers (moderato schema); flags override it. Never asks.",
                HelpName = "file.json"
            };
        var yes =
            new Option<bool>("--yes", "-y")
            {
                Description = "Never ask: missing values take their defaults (also in CI, or when the input is not a "
                    + "terminal)."
            };
        var dryRun =
            new Option<bool>("--dry-run") { Description = "Prints the answers and the plan; changes nothing." };
        var noBuild =
            new Option<bool>("--no-build")
            {
                Description = "Skips the first build (dotnet build, pnpm install, api:generate, pnpm build)."
            };
        var force =
            new Option<bool>("--force")
            {
                Description = "Generates into a non-empty folder; generated files replace existing ones (README and "
                    + "LICENSE are kept)."
            };
        var output =
            new Option<string?>("--output", "-o") { Description = "The app root. Default: the current folder." };

        var command = new Command(
            "new",
            "Starts a Moderato app: installs the matching Moderato.Templates, runs dotnet new moderato-app, writes "
            + ".claude/settings.json, fills the CLAUDE.md choices and runs the first build.")
        {
            name, from, yes, dryRun, noBuild, force, output,
        };
        var parameters = new List<(SchemaProperty Property, Option Option)>();
        foreach (var property in schema.Properties.Where(p => p.Flag is not null))
        {
            Option option = property.Type == "boolean"
                ? new Option<bool>(property.Flag!)
                : new Option<string>(property.Flag!);
            option.Description = HelpText.Option(property);
            command.Options.Add(option);
            parameters.Add((property, option));
        }

        command.SetAction(parsed =>
        {
            var given = new JsonObject();
            var file = parsed.GetValue(from);
            if (file is not null)
            {
                try
                {
                    given = JsonNode.Parse(
                        File.ReadAllText(Path.GetFullPath(file, env.CurrentDirectory)))?.AsObject() ?? [];
                }
                catch (Exception e) when (e is IOException or JsonException or InvalidOperationException
                    or UnauthorizedAccessException)
                {
                    env.Error.WriteLine($"--from {file}: {e.Message}");
                    return 1;
                }
            }

            if (parsed.GetValue(name) is { } app)
                given["name"] = app;
            foreach (var (property, option) in parameters.Where(p => parsed.GetResult(p.Option) is { Implicit: false }))
            {
                given[property.Name] = option is Option<bool> flag
                    ? JsonValue.Create(parsed.GetValue(flag))
                    : JsonValue.Create(parsed.GetValue((Option<string>)option));
            }

            var interactive = !parsed.GetValue(yes) && file is null && !env.IsInputRedirected && !IsSet(
                env,
                "CI") && !IsSet(
                env,
                "TF_BUILD");
            var request =
                new NewRequest(
                    given,
                    interactive,
                    parsed.GetValue(dryRun),
                    !parsed.GetValue(noBuild),
                    parsed.GetValue(force),
                    parsed.GetValue(output));
            return New(schema, request, env);
        });
        return command;
    }

    private sealed record NewRequest(
        JsonObject Given,
        bool IsInteractive,
        bool IsDryRun,
        bool IsBuildIncluded,
        bool IsForced,
        string? Output
    );

    private static int New(AppSchema schema, NewRequest request, CliEnvironment env)
    {
        if (Fails(schema.Validate(request.Given, isComplete: false), env))
            return 1;

        JsonObject answers;
        try
        {
            answers = Answers.Resolve(schema, request.Given, request.IsInteractive
                ? new Prompter(env.In, env.Out)
                : null);
        }
        catch (InvalidOperationException e)
        {
            env.Error.WriteLine(e.Message);
            return 1;
        }

        if (Fails(schema.Validate(answers, isComplete: true), env))
            return 1;

        var root = Path.GetFullPath(request.Output ?? ".", env.CurrentDirectory);
        var blockers = TargetDirectory.Blockers(root);
        if (blockers.Count > 0 && !request.IsForced)
        {
            env.Error.WriteLine(
                $"{root} is not empty: {string.Join(", ", blockers)}. Start in an empty folder (a new repository with "
                + "only .git, README, LICENSE, .gitignore and .gitattributes is fine) or pass --force.");
            return 1;
        }

        var plan = StartPlan.Create(answers, new StartSettings(root, env.Version, request.IsBuildIncluded));
        if (request.IsDryRun)
        {
            env.Out.WriteLine(answers.ToJsonString(Indented));
            env.Out.WriteLine($"Plan (Moderato {env.Version}, in {root}):");
            for (var i = 0; i < plan.Count; i++)
                env.Out.WriteLine($"{i + 1}. {plan[i].Describe(root)}");
            return 0;
        }

        if (env.Version == ClaudeSettings.DevelopmentVersion && (string?)answers["localFeed"] is not { Length: > 0 })
        {
            env.Error.WriteLine(
                $"Moderato.Cli {env.Version} is a local build: no Moderato.Templates of that version is published. "
                + "Pass --local-feed <folder> (node scripts/pack-local.mjs in the framework repo; for the frontend "
                    + "also --local-js), or run a released version.");
            return 1;
        }

        Directory.CreateDirectory(root);
        TargetDirectory.RemoveStaging(root);
        var exit = 1;
        try
        {
            exit = new PlanRunner(env.Processes, env.Out, env.Error).Run(plan, root);
        }
        finally
        {
            if (exit != 0)
                TargetDirectory.RemoveStaging(root);
        }

        if (exit == 0)
        {
            env.Out.WriteLine(
                $"{answers["name"]} is ready in {root}. Open Claude Code there; CLAUDE.md lists the choices still to "
                + "make.");
            if (!request.IsBuildIncluded && !string.IsNullOrEmpty((string?)answers["modules"]))
                env.Out.WriteLine(
                    "The modules register messages: after the first build run "
                    + $"{StartPlan.TopologyHint.Replace("<App>", (string)answers["name"]!, StringComparison.Ordinal)} "
                        + "to regenerate compose/servicebus-emulator.json.");
            if (!request.IsBuildIncluded && StartPlan.HasOtherLanguages(answers))
                env.Out.WriteLine(
                    "Languages other than en and nl: after the first build run "
                    + $"{StartPlan.LocalesHint.Replace("<App>", (string)answers["name"]!, StringComparison.Ordinal)} "
                        + "to write their locale files from the base language.");
        }
        return exit;
    }

    private static bool Fails(IReadOnlyList<string> problems, CliEnvironment env)
    {
        foreach (var problem in problems)
            env.Error.WriteLine(problem);
        return problems.Count > 0;
    }

    private static bool IsSet(CliEnvironment env, string variable) =>
        env.Variable(variable) is { Length: > 0 } value && !value.Equals(
            "false",
            StringComparison.OrdinalIgnoreCase) && value != "0";
}
