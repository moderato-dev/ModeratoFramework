using System.Text.Json.Nodes;

namespace Moderato.Cli.Tests;

public sealed class WritingTheClaudeSettings
{
    private static JsonNode Apply(string version) =>
        JsonNode.Parse(ClaudeSettings.Apply(Repo.Read("templates", "app", ".claude", "settings.json"), version))!;

    [Fact]
    public void A_release_pins_the_marketplace_to_the_release_tag_of_the_framework_version()
    {
        var settings = Apply("1.4.0");

        Assert.Equal("""{"source":"github","repo":"moderato-dev/ModeratoFramework","ref":"v1.4.0"}""",
            settings["extraKnownMarketplaces"]!["moderato"]!["source"]!.ToJsonString());
    }

    [Fact]
    public void The_development_version_follows_the_default_branch_without_a_ref()
    {
        Assert.Equal("""{"source":"github","repo":"moderato-dev/ModeratoFramework"}""",
            Apply("0.0.0-dev")["extraKnownMarketplaces"]!["moderato"]!["source"]!.ToJsonString());
    }

    [Fact]
    public void The_moderato_bundle_plugin_is_enabled()
    {
        Assert.True((bool)Apply("1.4.0")["enabledPlugins"]!["moderato@moderato"]!);
    }

    [Fact]
    public void Other_settings_are_kept()
    {
        var settings = JsonNode.Parse(
            ClaudeSettings.Apply("""{ "permissions": { "allow": ["Bash(dotnet build)"] } }""", "1.4.0"))!;

        Assert.Equal("Bash(dotnet build)", (string?)settings["permissions"]!["allow"]![0]);
    }
}
