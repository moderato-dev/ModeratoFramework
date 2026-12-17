namespace Moderato.Cli.Tests;

/// <summary>Records the commands instead of running them; <see cref="OnRun"/> can simulate their effect.</summary>
internal sealed class RecordingProcesses : IProcessRunner
{
    public List<string> Commands { get; } = [];

    public Func<string, IReadOnlyList<string>, string, int>? OnRun { get; init; }

    public int Run(string command, IReadOnlyList<string> arguments, string workingDirectory)
    {
        Commands.Add(string.Join(' ', [command, .. arguments]));
        return OnRun?.Invoke(command, arguments, workingDirectory) ?? 0;
    }
}
