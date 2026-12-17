using System.Diagnostics;

namespace Moderato.Cli;

/// <summary>Runs a command and returns its exit code; the seam the tests replace, so they assert commands without running them.</summary>
internal interface IProcessRunner
{
    int Run(string command, IReadOnlyList<string> arguments, string workingDirectory);
}

/// <summary>Runs commands with the console of the tool, so their output streams through.</summary>
internal sealed class ProcessRunner : IProcessRunner
{
    public int Run(string command, IReadOnlyList<string> arguments, string workingDirectory)
    {
        // pnpm is a .cmd shim on Windows, which only the command processor starts.
        var shim = OperatingSystem.IsWindows() && command == "pnpm";
        var start = new ProcessStartInfo(shim ? "cmd.exe" : command) { WorkingDirectory = workingDirectory, UseShellExecute = false };
        if (shim)
        {
            start.ArgumentList.Add("/c");
            start.ArgumentList.Add(command);
        }

        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{command} did not start.");
        process.WaitForExit();
        return process.ExitCode;
    }
}

/// <summary>Executes a plan step by step; the first failing step stops it.</summary>
internal sealed class PlanRunner(IProcessRunner processes, TextWriter output, TextWriter error)
{
    public int Run(IReadOnlyList<PlanStep> steps, string root)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            output.WriteLine($"{i + 1}/{steps.Count} {step.Describe(root)}");
            var exit = Execute(step);
            if (exit != 0)
            {
                error.WriteLine($"Step {i + 1} failed (exit {exit}): {step.Describe(root)}");
                return exit;
            }
        }

        return 0;
    }

    private int Execute(PlanStep step)
    {
        switch (step)
        {
            case RunStep run:
                return processes.Run(run.Command, run.Arguments, run.WorkingDirectory);
            case MoveGeneratedStep move:
                TargetDirectory.MoveGenerated(move.From, move.To);
                return 0;
            case WriteClaudeSettingsStep settings:
                Directory.CreateDirectory(Path.GetDirectoryName(settings.Path)!);
                File.WriteAllText(settings.Path, ClaudeSettings.Apply(File.Exists(settings.Path) ? File.ReadAllText(settings.Path) : "{}", settings.Version));
                return 0;
            case FillChoicesStep choices:
                File.WriteAllText(choices.Path, ChoicesTable.Fill(File.ReadAllText(choices.Path), AppSchema.Load(), choices.Answers));
                return 0;
            default:
                throw new InvalidOperationException($"Unknown plan step {step.GetType().Name}.");
        }
    }
}
