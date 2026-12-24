using System.Text.Json.Nodes;

namespace Moderato.Cli.Tests;

public sealed class RunningTheCommandLine : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly StringWriter _out = new();
    private readonly StringWriter _error = new();

    public void Dispose()
    {
        _folder.Dispose();
        _out.Dispose();
        _error.Dispose();
    }

    /// <summary>
    /// A reader that fails the test when the CLI reads from it: non-interactive runs never block on input.
    /// </summary>
    private sealed class NoInput : TextReader
    {
        public override string? ReadLine() =>
            throw new InvalidOperationException("The CLI read input in a non-interactive run.");

        public override int Read() =>
            throw new InvalidOperationException("The CLI read input in a non-interactive run.");
    }

    private static readonly string[] Required =
    [
        "--auth", "fake", "--tenant-resolvers", "path", "--tenant-catalog", "configuration", "--user-scope", "provider",
    ];

    private int Run(
        RecordingProcesses processes,
        string[] args,
        TextReader? input = null,
        bool isInputRedirected = false,
        Dictionary<string, string>? variables = null) =>
        CliApp.Run(
            args,
            new CliEnvironment(
                input ?? new NoInput(),
                _out,
                _error,
                isInputRedirected,
                name => variables?.GetValueOrDefault(name),
                _folder.Path,
                processes,
                "1.4.0"));

    /// <summary>
    /// Simulates `dotnet new moderato-app`: writes the files the CLI edits into the output folder (-o).
    /// </summary>
    private static int GenerateApp(string command, IReadOnlyList<string> arguments, string workingDirectory)
    {
        if (command != "dotnet" || arguments[1] != "moderato-app")
            return 0;

        var staging = Path.Combine(workingDirectory, arguments[5]);
        Directory.CreateDirectory(Path.Combine(staging, ".claude"));
        File.WriteAllText(
            Path.Combine(staging, ".claude", "settings.json"),
            Repo.Read("templates", "app", ".claude", "settings.json"));
        File.WriteAllText(
            Path.Combine(staging, "CLAUDE.md"),
            Repo.Read("templates", "app", "CLAUDE.md").Replace("ModeratoApp", arguments[3], StringComparison.Ordinal));
        File.WriteAllText(Path.Combine(staging, "README.md"), "# generated");
        File.WriteAllText(Path.Combine(staging, $"{arguments[3]}.slnx"), "<Solution />");
        return 0;
    }

    [Fact]
    public void A_dry_run_prints_the_answers_and_the_plan_and_runs_nothing()
    {
        var processes = new RecordingProcesses();

        var exit = Run(processes, ["new", "Ticketing", .. Required, "--worker", "--dry-run", "--yes"]);

        Assert.Equal(0, exit);
        Assert.Empty(processes.Commands);
        Assert.Contains("\"worker\": true", _out.ToString(), StringComparison.Ordinal);
        Assert.Contains(
            "1. dotnet new install Moderato.Templates::1.4.0 --force",
            _out.ToString(),
            StringComparison.Ordinal);
        Assert.Contains("9. pnpm build", _out.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_modules_flag_adds_a_module_step_per_name_to_the_plan()
    {
        var exit = Run(
            new RecordingProcesses(),
            ["new", "Ticketing", .. Required, "--modules", "Catalog,Orders", "--dry-run", "--yes"]);

        Assert.Equal(0, exit);
        Assert.Contains(
            "dotnet new moderato-module -n Orders --app Ticketing",
            _out.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Modules_without_the_build_tell_how_to_regenerate_the_emulator_topology()
    {
        var exit = Run(
            new RecordingProcesses { OnRun = GenerateApp },
            ["new", "Ticketing", .. Required, "--modules", "Catalog", "--yes", "--no-build"]);

        Assert.Equal(0, exit);
        Assert.Contains(
            "MODERATO_WRITE_EMULATOR_CONFIG=compose/servicebus-emulator.json dotnet test --project "
            + "tests/Ticketing.ConventionTests",
            _out.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Flags_override_the_answers_file()
    {
        var file = _folder.Write(
            "answers/app.json",
            """{ "name": "Ticketing", "hosting": "app-service", "worker": true }""");

        var exit = Run(
            new RecordingProcesses(),
            ["new", "--from", file, .. Required, "--hosting", "functions", "--dry-run", "-o", "app"]);

        Assert.Equal(0, exit);
        var answers = JsonNode.Parse(_out.ToString()[.._out.ToString().IndexOf("\nPlan", StringComparison.Ordinal)])!;
        Assert.Equal("functions", (string?)answers["hosting"]);
        Assert.True((bool)answers["worker"]!);
    }

    [Fact]
    public void An_answers_file_outside_the_schema_stops_before_anything_runs()
    {
        var file = _folder.Write(
            "answers/app.json",
            """{ "name": "Ticketing", "hosting": "heroku", "colour": "red" }""");
        var processes = new RecordingProcesses();

        var exit = Run(processes, ["new", "--from", file]);

        Assert.Equal(1, exit);
        Assert.Empty(processes.Commands);
        Assert.Contains("hosting: 'heroku' is not one of", _error.ToString(), StringComparison.Ordinal);
        Assert.Contains("unknown property 'colour'", _error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("CI")]
    [InlineData("TF_BUILD")]
    public void A_ci_run_takes_the_defaults_and_never_reads_input(string variable)
    {
        var exit = Run(
            new RecordingProcesses(),
            ["new", "Ticketing", .. Required, "--dry-run"],
            variables: new() { [variable] = "true" });

        Assert.Equal(0, exit);
        Assert.Contains("\"hosting\": \"undecided\"", _out.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Redirected_input_is_never_read()
    {
        Assert.Equal(
            0,
            Run(
                new RecordingProcesses(),
                ["new", "Ticketing", .. Required, "--dry-run"],
                isInputRedirected: true));
    }

    [Fact]
    public void A_missing_name_in_a_non_interactive_run_fails_instead_of_asking()
    {
        var exit = Run(new RecordingProcesses(), ["new", "--yes", "--dry-run"]);

        Assert.Equal(1, exit);
        Assert.Contains("name: required", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void An_interactive_run_asks_for_the_missing_values()
    {
        var exit = Run(
            new RecordingProcesses(),
            ["new", "--dry-run"],
            input: new StringReader("Ticketing\n\n\n\n\nfunctions\nfake\n\n\n\npath\nconfiguration\nprovider\n\n\n"));

        Assert.Equal(0, exit);
        Assert.Contains("\"name\": \"Ticketing\"", _out.ToString(), StringComparison.Ordinal);
        Assert.Contains("\"hosting\": \"functions\"", _out.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void An_interactive_run_asks_for_auth_with_its_choices_until_one_is_given()
    {
        var exit = Run(
            new RecordingProcesses(),
            ["new", "Ticketing", "--dry-run"],
            input: new StringReader("\n\n\n\n\n\noidc\n\n\n\npath\nconfiguration\nprovider\n\n\n"));

        Assert.Equal(0, exit);
        Assert.Contains("auth [fake | oidc | windows | local | none]: ", _out.ToString(), StringComparison.Ordinal);
        Assert.Contains("auth: '' is not one of", _out.ToString(), StringComparison.Ordinal);
        Assert.Contains("\"auth\": \"oidc\"", _out.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--yes", null, false)]
    [InlineData(null, "CI", false)]
    [InlineData(null, null, true)]
    public void A_non_interactive_run_without_auth_fails_lists_the_choices_and_generates_nothing(
        string? yes,
        string? variable,
        bool isInputRedirected)
    {
        var processes = new RecordingProcesses();
        string[] args = yes is null ? ["new", "Ticketing", "--no-build"] : ["new", "Ticketing", yes, "--no-build"];

        var exit = Run(processes, args, isInputRedirected: isInputRedirected, variables: variable is null
            ? null
            : new() { [variable] = "true" });

        Assert.Equal(1, exit);
        Assert.Empty(processes.Commands);
        Assert.Contains(
            "auth: required; pass --auth fake|oidc|windows|local|none",
            _error.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_non_empty_directory_is_refused_without_force()
    {
        _folder.Write("src/Program.cs");
        var processes = new RecordingProcesses();

        var exit = Run(processes, ["new", "Ticketing", .. Required, "--yes"]);

        Assert.Equal(1, exit);
        Assert.Empty(processes.Commands);
        Assert.Contains("not empty: src", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_generates_moves_configures_and_builds_keeping_the_existing_readme()
    {
        _folder.Write("README.md", "# mine");
        var processes = new RecordingProcesses { OnRun = GenerateApp };

        var exit = Run(processes, ["new", "Ticketing", .. Required, "--yes", "--hosting", "container-apps"]);

        Assert.Equal(0, exit);
        Assert.Equal(
        [
            "dotnet new install Moderato.Templates::1.4.0 --force",
            "dotnet new moderato-app -n Ticketing -o .moderato-new --moderato-version 1.4.0 --auth fake "
                + "--tenant-resolvers path --tenant-catalog configuration --user-scope provider",
            "dotnet build Ticketing.slnx",
            "pnpm install --no-frozen-lockfile",
            "pnpm api:generate",
            "pnpm build",
        ], processes.Commands);
        Assert.Equal("# mine", File.ReadAllText(Path.Combine(_folder.Path, "README.md")));
        Assert.False(Directory.Exists(Path.Combine(_folder.Path, ".moderato-new")));
        Assert.Contains(
            "\"ref\": \"v1.4.0\"",
            File.ReadAllText(Path.Combine(_folder.Path, ".claude", "settings.json")),
            StringComparison.Ordinal);
        Assert.Contains(
            "|Hosting|Container Apps;",
            File.ReadAllText(Path.Combine(_folder.Path, "CLAUDE.md")),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_failing_step_stops_the_run_and_names_the_step()
    {
        var processes = new RecordingProcesses
        {
            OnRun = (command, arguments, dir) => arguments[0] == "build"
            ? 3
            : GenerateApp(command, arguments, dir)
        };

        var exit = Run(processes, ["new", "Ticketing", .. Required, "--yes"]);

        Assert.Equal(3, exit);
        Assert.Equal("dotnet build Ticketing.slnx", processes.Commands[^1]);
        Assert.Contains(
            "Step 6 failed (exit 3): dotnet build Ticketing.slnx",
            _error.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_failing_build_says_which_commands_finish_the_first_build()
    {
        var processes = new RecordingProcesses
        {
            OnRun = (command, arguments, dir) => arguments[0] == "build"
            ? 3
            : GenerateApp(command, arguments, dir)
        };

        Run(processes, ["new", "Ticketing", .. Required, "--yes"]);

        Assert.Contains(
            "finish the first build by hand: dotnet build Ticketing.slnx && pnpm install --no-frozen-lockfile && pnpm "
            + "api:generate && pnpm build",
            _error.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_failing_generation_leaves_no_staging_folder_and_can_simply_run_again()
    {
        var processes = new RecordingProcesses
        {
            OnRun = (command, arguments, dir) =>
            {
                GenerateApp(command, arguments, dir);
                return arguments[1] == "moderato-app" ? 5 : 0;
            },
        };

        var exit = Run(processes, ["new", "Ticketing", .. Required, "--yes"]);

        Assert.Equal(5, exit);
        Assert.False(Directory.Exists(Path.Combine(_folder.Path, ".moderato-new")));
        Assert.Contains(
            "Nothing was moved: fix the cause and run the same command again.",
            _error.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_staging_folder_left_by_an_earlier_run_is_removed_before_generating()
    {
        _folder.Write(".moderato-new/stale.txt");
        var stalePresentAtGenerate = true;
        var processes = new RecordingProcesses
        {
            OnRun = (command, arguments, dir) =>
            {
                if (arguments[1] == "moderato-app")
                    stalePresentAtGenerate = File.Exists(Path.Combine(dir, ".moderato-new", "stale.txt"));
                return GenerateApp(command, arguments, dir);
            },
        };

        Assert.Equal(0, Run(processes, ["new", "Ticketing", .. Required, "--yes", "--no-build"]));
        Assert.False(stalePresentAtGenerate);
        Assert.False(File.Exists(Path.Combine(_folder.Path, "stale.txt")));
    }

    [Fact]
    public void The_development_version_without_a_local_feed_stops_before_anything_runs()
    {
        var processes = new RecordingProcesses();

        var exit = CliApp.Run(
            ["new", "Ticketing", .. Required, "--yes"],
            new CliEnvironment(new NoInput(), _out, _error, false, _ => null, _folder.Path, processes, "0.0.0-dev"));

        Assert.Equal(1, exit);
        Assert.Empty(processes.Commands);
        Assert.Contains("--local-feed", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_schema_command_prints_the_schema_shipped_with_the_tool()
    {
        Assert.Equal(0, Run(new RecordingProcesses(), ["schema"]));

        Assert.Equal(AppSchema.Load().Text.Trim(), _out.ToString().Trim());
    }

    [Fact]
    public void Help_on_a_topic_renders_the_parameter_from_the_schema()
    {
        Assert.Equal(0, Run(new RecordingProcesses(), ["help", "auth"]));

        var text = _out.ToString();
        Assert.Contains("--auth", text, StringComparison.Ordinal);
        Assert.Contains(AppSchema.Load().Find("auth")!.Description, text, StringComparison.Ordinal);
        Assert.Contains("fake: Fake OIDC (choose a provider before production)", text, StringComparison.Ordinal);
        Assert.Contains("Default: none (required)", text, StringComparison.Ordinal);
        Assert.Contains("Ask: Always: a business decision per app", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Help_without_a_topic_lists_every_parameter()
    {
        Assert.Equal(0, Run(new RecordingProcesses(), ["help"]));

        Assert.All(
            AppSchema.Load().Properties.Where(p => p.Flag is not null),
            p => Assert.Contains(p.Flag!, _out.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public void An_unknown_help_topic_fails_and_lists_the_topics()
    {
        Assert.Equal(1, Run(new RecordingProcesses(), ["help", "colour"]));

        Assert.Contains("worker", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_help_of_new_describes_every_option_from_the_schema()
    {
        Assert.Equal(0, Run(new RecordingProcesses(), ["new", "--help"]));

        Assert.Contains("--auth", _out.ToString(), StringComparison.Ordinal);
        Assert.Contains("How users sign in", _out.ToString(), StringComparison.Ordinal);
        Assert.Contains("--from", _out.ToString(), StringComparison.Ordinal);
    }
}
