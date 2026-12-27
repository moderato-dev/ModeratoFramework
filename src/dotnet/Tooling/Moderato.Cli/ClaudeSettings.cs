using System.Text.Json;
using System.Text.Json.Nodes;

namespace Moderato.Cli;

internal static class ClaudeSettings
{
    public const string Repository = "moderato-dev/ModeratoFramework";

    public const string Plugin = "moderato";

    // The placeholder of committed files (ADR-0038): local work follows the default branch.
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
