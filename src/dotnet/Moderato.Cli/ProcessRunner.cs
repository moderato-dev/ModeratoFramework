using System.Diagnostics;

namespace Moderato.Cli;

/// <summary>
/// Runs a command and returns its exit code; the seam the tests replace, so they assert commands without running them.
/// </summary>
internal interface IProcessRunner
{
    int Run(
        string command,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment = null);
}

/// <summary>Runs commands with the console of the tool, so their output streams through.</summary>
internal sealed class ProcessRunner : IProcessRunner
{
    public int Run(
        string command,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        // pnpm is a .cmd shim on Windows, which only the command processor starts.
        var shim = OperatingSystem.IsWindows() && command == "pnpm";
        var start = new ProcessStartInfo(shim
            ? "cmd.exe"
            : command)
        { WorkingDirectory = workingDirectory, UseShellExecute = false };
        if (shim)
        {
            start.ArgumentList.Add("/c");
            start.ArgumentList.Add(command);
        }

        foreach (var (key, value) in environment ?? new Dictionary<string, string>())
            start.Environment[key] = value;
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{command} did not start.");
        process.WaitForExit();
        return process.ExitCode;
    }
}

/// <summary>Executes a plan step by step; the first failing step stops it.</summary>
internal sealed class PlanRunner(
    IProcessRunner processes,
    TextWriter output,
    TextWriter error
)
{
    public int Run(IReadOnlyList<PlanStep> steps, string root)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            output.WriteLine($"{i + 1}/{steps.Count} {step.Describe(root)}");
            int exit;
            try
            {
                exit = Execute(step);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException
                or System.Text.Json.JsonException)
            {
                error.WriteLine(e.Message);
                exit = 1;
            }

            if (exit != 0)
            {
                error.WriteLine($"Step {i + 1} failed (exit {exit}): {step.Describe(root)}");
                error.WriteLine(RetryHint(steps, i, root));
                return exit;
            }
        }

        return 0;
    }

    /// <summary>
    /// How to go on: before the move nothing changed; after it the files are in place, so only the rest remains.
    /// </summary>
    private static string RetryHint(IReadOnlyList<PlanStep> steps, int failed, string root)
    {
        var moved = steps.Select((s, i) => (s, i)).First(x => x.s is MoveGeneratedStep).i;
        var filled = steps.Select((s, i) => (s, i)).First(x => x.s is FillChoicesStep).i;
        if (failed < moved)
            return "Nothing was moved: fix the cause and run the same command again.";

        if (failed <= filled)
            return "The generated files are in place: fix the cause and run the same command again with --force.";

        var rest = steps.Skip(failed).Select(s => s.Describe(root));
        return $"The app is generated and configured; finish the first build by hand: {string.Join(" && ", rest)}";
    }

    private int Execute(PlanStep step)
    {
        switch (step)
        {
            case RunStep run:
                return processes.Run(run.Command, run.Arguments, run.WorkingDirectory, run.Environment);
            case MoveGeneratedStep move:
                TargetDirectory.MoveGenerated(move.From, move.To);
                return 0;
            case WriteClaudeSettingsStep settings:
                Directory.CreateDirectory(Path.GetDirectoryName(settings.Path)!);
                File.WriteAllText(settings.Path, ClaudeSettings.Apply(File.Exists(settings.Path)
                    ? File.ReadAllText(settings.Path)
                    : "{}", settings.Version));
                return 0;
            case FillChoicesStep choices:
                File.WriteAllText(
                    choices.Path,
                    ChoicesTable.Fill(File.ReadAllText(choices.Path), AppSchema.Load(), choices.Answers));
                return 0;
            default:
                throw new InvalidOperationException($"Unknown plan step {step.GetType().Name}.");
        }
    }
}
