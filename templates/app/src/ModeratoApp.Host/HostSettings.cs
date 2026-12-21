using System.Text.Json;

namespace ModeratoApp.Host;

/// <summary>
/// The names the web host shares with the Migrator and the tests: the connection strings and the cultures. Its
/// settings: <see cref="WebHostOptions"/>.
/// </summary>
public static class HostSettings
{
    /// <summary>The configuration section of the connection strings (<c>GetConnectionString</c> reads it).</summary>
    public const string ConnectionStringsSection = "ConnectionStrings";

    /// <summary>The audit module's database.</summary>
    public const string AuditConnectionStringName = "Audit";

    /// <summary>The identity module's database (local sign-in accounts, schema <c>identity</c>).</summary>
    public const string IdentityConnectionStringName = "Identity";

    /// <summary>Hangfire's database.</summary>
    public const string JobsConnectionStringName = "Jobs";

    /// <summary>
    /// The connection string every database falls back to when it has none of its own (one database for the whole app).
    /// </summary>
    public const string DefaultConnectionStringName = "Default";

    /// <summary>
    /// The connection string <paramref name="name"/>, else <see cref="DefaultConnectionStringName"/>.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="name">The database's connection string name.</param>
    /// <returns>The connection string.</returns>
    public static string ConnectionString(IConfiguration configuration, string name)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return configuration.GetConnectionString(name) ?? configuration.GetConnectionString(DefaultConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{name}' (or '{DefaultConnectionStringName}') is missing.");
    }

    /// <summary>
    /// The cultures of the app from <c>languages.json</c> (the app root, copied next to the assembly): the base
    /// language first (default culture and last fallback), then the extra languages. Add a language there, not here.
    /// </summary>
    public static readonly string[] Cultures = ReadCultures(Path.Combine(AppContext.BaseDirectory, "languages.json"));

    private static string[] ReadCultures(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        return [
            root.GetProperty("base").GetString()!,
            .. root.GetProperty("extra").EnumerateArray().Select(language => language.GetString()!)
        ];
    }
}
