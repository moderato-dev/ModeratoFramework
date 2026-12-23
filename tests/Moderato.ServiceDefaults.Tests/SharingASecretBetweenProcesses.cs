using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.UserSecrets;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

[assembly: UserSecretsId(Moderato.ServiceDefaults.Tests.SharingASecretBetweenProcesses.UserSecretsId)]

namespace Moderato.ServiceDefaults.Tests;

public sealed class SharingASecretBetweenProcesses : IDisposable
{
    public const string UserSecretsId = "moderato-servicedefaults-tests";
    private const string Key = "Payments:FakePsp:WebhookSecret";

    private static readonly string SecretsPath = PathHelper.GetSecretsPathFromSecretsId(UserSecretsId);

    public SharingASecretBetweenProcesses() => DeleteSecrets();

    public void Dispose() => DeleteSecrets();

    [Fact]
    public async Task In_Development_a_missing_secret_is_generated_and_the_host_starts_with_it()
    {
        using var host = await StartAsync(Environments.Development);

        Assert.True(Secret(host)!.Length >= 32);
    }

    [Fact]
    public async Task Another_process_with_the_same_user_secrets_reads_the_same_secret()
    {
        using var host = await StartAsync(Environments.Development);
        using var other = await StartAsync(Environments.Development);

        Assert.Equal(Secret(host), Secret(other));
    }

    [Fact]
    public async Task Processes_starting_together_agree_on_one_secret()
    {
        // both read their configuration before either has a secret
        var builders = Enumerable.Range(0, 8).Select(_ => Builder(Environments.Development)).ToArray();

        await Task.WhenAll(
            builders.Select(builder => Task.Run(
                () => builder.AddModeratoSharedSecret(Key),
                TestContext.Current.CancellationToken)));

        Assert.Single(builders.Select(builder => builder.Configuration[Key]).Distinct());
    }

    [Fact]
    public async Task Processes_started_from_two_terminals_agree_on_every_secret()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "setsid (a terminal session of its own) is a Linux command");
        var folder = Directory.CreateTempSubdirectory("moderato-shared-secret-");
        try
        {
            var secrets = await Task.WhenAll(
                GenerateInItsOwnSessionAsync(folder.FullName, "host"),
                GenerateInItsOwnSessionAsync(folder.FullName, "tool"));

            Assert.Equal(GeneratingSecretsInAnotherProcess.SecretCount, secrets[0].Distinct().Count());
            Assert.Equal(secrets[0], secrets[1]);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Two_apps_do_not_get_the_same_secret()
    {
        using var host = await StartAsync(Environments.Development);
        var first = Secret(host);
        DeleteSecrets();
        using var other = await StartAsync(Environments.Development);

        Assert.NotEqual(first, Secret(other));
    }

    [Fact]
    public async Task The_other_user_secrets_stay()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SecretsPath)!);
        await File.WriteAllTextAsync(
            SecretsPath,
            """
            {
              // set by hand
              "ConnectionStrings": { "Default": "Server=mine" },
            }
            """,
            TestContext.Current.CancellationToken);

        using var host = await StartAsync(Environments.Development);
        using var other = await StartAsync(Environments.Development);

        Assert.Equal("Server=mine", Configuration(other).GetConnectionString("Default"));
        Assert.Equal(Secret(host), Secret(other));
    }

    [Fact]
    public async Task A_configured_secret_is_kept_and_nothing_is_written()
    {
        using var host = await StartAsync(Environments.Development, "configured-secret");

        Assert.Equal("configured-secret", Secret(host));
        Assert.False(File.Exists(SecretsPath));
    }

    [Theory]
    [InlineData("Testing")]
    [InlineData("Staging")]
    [InlineData("Production")]
    public async Task In_any_other_environment_a_missing_secret_fails_the_start_naming_its_key(string environment)
    {
        var failure = await Assert.ThrowsAsync<OptionsValidationException>(() => StartAsync(environment));

        Assert.Contains(Key, failure.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(SecretsPath));
    }

    [Fact]
    public async Task Every_missing_secret_is_named_at_once()
    {
        var builder = Builder(Environments.Production);
        builder.AddModeratoSharedSecret(Key).AddModeratoSharedSecret("Billing:SigningKey");
        using var host = builder.Build();

        var failure = await Assert.ThrowsAsync<OptionsValidationException>(
            () => host.StartAsync(TestContext.Current.CancellationToken));

        Assert.Contains(Key, failure.Message, StringComparison.Ordinal);
        Assert.Contains("Billing:SigningKey", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task In_Production_a_configured_secret_starts_the_host()
    {
        using var host = await StartAsync(Environments.Production, "from-key-vault");

        Assert.Equal("from-key-vault", Secret(host));
    }

    [Fact]
    public void In_Development_an_app_without_a_user_secrets_id_is_told_how_to_set_one()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Development,
            ApplicationName = "Moderato.ServiceDefaults",
        });

        var failure = Assert.Throws<InvalidOperationException>(() => builder.AddModeratoSharedSecret(Key));

        Assert.Contains("UserSecretsId", failure.Message, StringComparison.Ordinal);
    }

    private static async Task<string[]> GenerateInItsOwnSessionAsync(string folder, string name)
    {
        var start = new ProcessStartInfo("setsid")
        {
            ArgumentList =
            {
                "--wait",
                "dotnet",
                typeof(GeneratingSecretsInAnotherProcess).Assembly.Location,
                "-explicit",
                "only",
                "-class",
                typeof(GeneratingSecretsInAnotherProcess).FullName!,
            },
            Environment =
            {
                [GeneratingSecretsInAnotherProcess.FolderVariable] = folder,
                [GeneratingSecretsInAnotherProcess.NameVariable] = name,
            },
            RedirectStandardOutput = true,
        };
        using var process = Process.Start(start)!;
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.True(process.ExitCode == 0, output);
        return await File.ReadAllLinesAsync(
            GeneratingSecretsInAnotherProcess.ResultPath(folder, name),
            TestContext.Current.CancellationToken);
    }

    internal static HostApplicationBuilder Builder(string environment) =>
        Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = environment,
            ApplicationName = typeof(SharingASecretBetweenProcesses).Assembly.GetName().Name,
        });

    private static async Task<IHost> StartAsync(string environment, string? configured = null)
    {
        var builder = Builder(environment);
        if (configured is not null)
            builder.Configuration[Key] = configured;

        builder.AddModeratoSharedSecret(Key);
        var host = builder.Build();
        try
        {
            await host.StartAsync(TestContext.Current.CancellationToken);
            return host;
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    private static IConfiguration Configuration(IHost host) =>
        (IConfiguration)host.Services.GetService(typeof(IConfiguration))!;

    private static string? Secret(IHost host) => Configuration(host)[Key];

    private static void DeleteSecrets()
    {
        if (File.Exists(SecretsPath))
            File.Delete(SecretsPath);
    }
}
