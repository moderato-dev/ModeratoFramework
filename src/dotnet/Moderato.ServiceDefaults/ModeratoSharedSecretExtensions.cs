using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.UserSecrets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Moderato.ServiceDefaults;

/// <summary>A secret two processes of one app share, never in git (ADR-0017).</summary>
public static class ModeratoSharedSecretExtensions
{
    private const int SecretBytes = 32;

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>
    /// Requires the secret <paramref name="key"/>. In Development a missing one is generated once into the user secrets
    /// of the app (<c>UserSecretsId</c>, the same for every project of the solution), so every process reads the same
    /// value. In any other environment a missing one fails the start.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="key">The configuration key, e.g. <c>Payments:FakePsp:WebhookSecret</c>.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="InvalidOperationException">Development, and the application has no
    /// <c>UserSecretsId</c>.</exception>
    public static TBuilder AddModeratoSharedSecret<TBuilder>(this TBuilder builder, string key)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        if (builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(builder.Configuration[key]))
            builder.Configuration[key] = ReadOrGenerate(UserSecretsId(builder.Environment.ApplicationName, key), key);

        // At start, not now: a test host adds its settings after this call; the build-time OpenAPI run skips it.
        builder.Services.AddOptions<SharedSecrets>()
            .Validate<IConfiguration>(
                (_, configuration) => !string.IsNullOrWhiteSpace(configuration[key]),
                $"The secret '{key}' is missing: set it explicitly in this environment (Key Vault reference or "
                + "environment variable). It is generated in Development only.")
            .ValidateOnStart();
        return builder;
    }

    private static string UserSecretsId(string applicationName, string key) =>
        Assembly.Load(new AssemblyName(applicationName)).GetCustomAttribute<UserSecretsIdAttribute>()?.UserSecretsId
            ?? throw new InvalidOperationException(
                $"The secret '{key}' cannot be generated: '{applicationName}' has no user secrets. Set "
                + "<UserSecretsId>dotnet-<solution name></UserSecretsId> in the app's Directory.Build.props.");

    private static string ReadOrGenerate(string userSecretsId, string key)
    {
        var path = PathHelper.GetSecretsPathFromSecretsId(userSecretsId);
        // The processes of an app start together: one generates, the others wait and read.
        // They may run in different terminals, each a session of its own; the user secrets are per user.
        using var mutex = new Mutex(
            initiallyOwned: false,
            $"moderato-user-secrets-{userSecretsId}",
            new NamedWaitHandleOptions { CurrentSessionOnly = false, CurrentUserOnly = true });
        try
        {
            mutex.WaitOne();
        }
        catch (AbandonedMutexException)
        {
            // The owner stopped halfway; the file is replaced as a whole, so it is intact and the mutex is ours.
        }

        try
        {
            var secrets = Read(path);
            if (secrets.TryGetValue(key, out var existing) && !string.IsNullOrWhiteSpace(existing))
                return existing;

            var secret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(SecretBytes));
            secrets[key] = secret;
            Write(path, secrets);
            return secret;
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    // Flat keys, the format dotnet user-secrets writes; it reads the nested form too.
    private static Dictionary<string, string> Read(string path) =>
        new ConfigurationBuilder().AddJsonFile(path, optional: true).Build().AsEnumerable()
            .Where(setting => setting.Value is not null)
            .ToDictionary(setting => setting.Key, setting => setting.Value!, StringComparer.OrdinalIgnoreCase);

    private static void Write(string path, Dictionary<string, string> secrets)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Replaced as a whole, readable by this user only.
        var temporary = path + ".tmp";
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

        using (var stream = new FileStream(temporary, options))
            JsonSerializer.Serialize(stream, secrets, Indented);

        File.Move(temporary, path, overwrite: true);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1812",
        Justification = "Created by the options system; it only carries the validations.")]
    private sealed class SharedSecrets;
}
