namespace Moderato.Cli.Tests;

/// <summary>Records the commands instead of running them; <see cref="OnRun"/> can simulate their effect.</summary>
internal sealed class RecordingProcesses : IProcessRunner
{
    public List<string> Commands { get; } = [];

    public Func<string, IReadOnlyList<string>, string, int>? OnRun { get; init; }

    public int Run(
        string command,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        Commands.Add(
            string.Join(
                ' ',
                [
                    .. (environment ?? new Dictionary<string, string>()).Select(e => $"{e.Key}={e.Value}"),
                    command,
                    .. arguments
                ]));
        return OnRun?.Invoke(command, arguments, workingDirectory) ?? 0;
    }
}
