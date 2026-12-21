using System.Text.Json;
using System.Text.Json.Nodes;

namespace Moderato.Cli;

/// <summary>
/// The app's .claude/settings.json: the Moderato marketplace pinned to the release tag of the framework version (#141)
/// and the moderato bundle plugin, which installs every Moderato plugin of that version. Other settings are kept.
/// </summary>
internal static class ClaudeSettings
{
    public const string Repository = "moderato-dev/ModeratoFramework";

    public const string Plugin = "moderato";

    /// <summary>The placeholder of committed files (ADR-0038): local work follows the default branch.</summary>
    public const string DevelopmentVersion = "0.0.0-dev";

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static string? MarketplaceRef(string version) => version == DevelopmentVersion ? null : $"v{version}";

    public static string Apply(string json, string version)
    {
        var settings = JsonNode.Parse(json)?.AsObject() ?? [];
        var source = new JsonObject { ["source"] = "github", ["repo"] = Repository };
        if (MarketplaceRef(version) is { } tag)
            source["ref"] = tag;

        var marketplaces = settings["extraKnownMarketplaces"] as JsonObject ?? [];
        marketplaces[Plugin] = new JsonObject { ["source"] = source };
        settings["extraKnownMarketplaces"] = marketplaces;

        var plugins = settings["enabledPlugins"] as JsonObject ?? [];
        plugins[$"{Plugin}@{Plugin}"] = true;
        settings["enabledPlugins"] = plugins;
        return settings.ToJsonString(Indented) + "\n";
    }
}
