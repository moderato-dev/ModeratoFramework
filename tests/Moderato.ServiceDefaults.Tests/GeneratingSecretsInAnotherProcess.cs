namespace Moderato.ServiceDefaults.Tests;

/// <summary>
/// The other process of <see cref="SharingASecretBetweenProcesses"/>: explicit, so a normal run leaves it out.
/// </summary>
public sealed class GeneratingSecretsInAnotherProcess
{
    public const string FolderVariable = "MODERATO_SHARED_SECRET_FOLDER";
    public const string NameVariable = "MODERATO_SHARED_SECRET_NAME";
    // Many keys, so the two processes meet in the generation many times.
    public const int SecretCount = 100;
    private const int ProcessCount = 2;

    public static string ResultPath(string folder, string name) => Path.Combine(folder, $"{name}.txt");

    [Fact(Explicit = true)]
    public async Task Generates_the_secrets_when_every_process_is_ready()
    {
        var folder = Environment.GetEnvironmentVariable(FolderVariable);
        var name = Environment.GetEnvironmentVariable(NameVariable);
        Assert.SkipWhen(folder is null || name is null, "Started by SharingASecretBetweenProcesses only");
        var builder = SharingASecretBetweenProcesses.Builder("Development");
        var keys = Enumerable.Range(0, SecretCount).Select(number => $"Shared:Secret{number}").ToArray();
        await WaitForTheOtherProcessAsync(folder, name);

        foreach (var key in keys)
            builder.AddModeratoSharedSecret(key);

        await File.WriteAllLinesAsync(
            ResultPath(folder, name),
            keys.Select(key => builder.Configuration[key]!),
            TestContext.Current.CancellationToken);
    }

    private static async Task WaitForTheOtherProcessAsync(string folder, string name)
    {
        await File.WriteAllTextAsync(
            Path.Combine(folder, $"{name}.ready"),
            string.Empty,
            TestContext.Current.CancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(1));
        while (Directory.GetFiles(folder, "*.ready").Length < ProcessCount)
            await Task.Delay(TimeSpan.FromMilliseconds(5), timeout.Token);
    }
}
