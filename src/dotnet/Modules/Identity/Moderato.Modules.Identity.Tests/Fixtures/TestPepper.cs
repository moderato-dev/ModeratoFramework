using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;

namespace Moderato.Modules.Identity.Tests;

internal static class TestPepper
{
    private const string Section = "Moderato:Identity:Passwords";

    public static string Secret { get; } = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    public static Dictionary<string, string?> Settings { get; } = Of(null, ("v1", Secret));

    public static Dictionary<string, string?> Of(string? current, params (string Version, string Secret)[] peppers)
    {
        var settings = peppers.ToDictionary(p => $"{Section}:Peppers:{p.Version}", p => (string?)p.Secret);
        settings[$"{Section}:CurrentPepper"] = current;
        return settings;
    }

    public static Dictionary<string, string?> With(
        this Dictionary<string, string?> settings,
        string name,
        string value) =>
        new(settings) { [$"{Section}:{name}"] = value };

    public static void AddTestPepper(this IConfigurationBuilder configuration) =>
        configuration.AddInMemoryCollection(Settings);
}
