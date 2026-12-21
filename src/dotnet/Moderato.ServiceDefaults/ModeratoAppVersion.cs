using System.Reflection;

namespace Moderato.ServiceDefaults;

/// <summary>
/// The app version (ADR-0046): from the git tag at build time (MinVer), on every response and in telemetry.
/// </summary>
public static class ModeratoAppVersion
{
    /// <summary>
    /// The response header with the app version; the shell compares it with the version the frontend was built with.
    /// </summary>
    public const string HeaderName = "Moderato-App-Version";

    /// <summary>
    /// The informational version of the entry assembly without build metadata (<c>2026.3.1+abc123</c> →
    /// <c>2026.3.1</c>).
    /// </summary>
    internal static string? OfEntryAssembly()
    {
        var informational = Assembly.GetEntryAssembly()
            ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;
        if (string.IsNullOrWhiteSpace(informational))
            return null;

        var metadata = informational.IndexOf('+', StringComparison.Ordinal);
        return metadata < 0 ? informational : informational[..metadata];
    }
}
