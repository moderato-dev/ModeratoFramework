using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class FrameworkVersionsMatching : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("moderato-versions-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Write(string relativePath, string content)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static string GlobalJson(string version) =>
        $$"""{ "sdk": { "version": "11.0.100" }, "msbuild-sdks": { "Moderato.Sdk": "{{version}}" } }""";

    private static string Settings(string reference) =>
        $$"""
        { "extraKnownMarketplaces": { "moderato": { "source": { "source": "git", "url": "x", "ref": "{{reference}}" } } }, "enabledPlugins": { "moderato@moderato": true } }
        """;

    private static string PackageJson(string version) =>
        $$"""{ "dependencies": { "@moderato-dev/ui": "^{{version}}", "react": "^19.0.0" } }""";

    [Fact]
    public void Sdk_npm_packages_and_plugin_marketplace_at_the_same_version_conform()
    {
        Write("global.json", GlobalJson("0.3.0"));
        Write("package.json", PackageJson("0.3.0"));
        Write(".claude/settings.json", Settings("v0.3.0"));

        FrameworkConventions.VersionsMatch(_root);
    }

    [Fact]
    public void Every_part_at_another_version_is_listed_with_its_file()
    {
        Write("global.json", GlobalJson("0.3.0"));
        Write("src/web/package.json", PackageJson("0.2.0"));
        Write(".claude/settings.json", Settings("v0.1.0"));

        var message = Violations.Of(() => FrameworkConventions.VersionsMatch(_root));

        Assert.Contains("0.3.0", message, StringComparison.Ordinal);
        Assert.Contains("package.json", message, StringComparison.Ordinal);
        Assert.Contains("0.2.0", message, StringComparison.Ordinal);
        Assert.Contains("settings.json", message, StringComparison.Ordinal);
        Assert.Contains("0.1.0", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Dependencies_installed_under_node_modules_are_not_checked()
    {
        Write("global.json", GlobalJson("0.3.0"));
        Write("node_modules/@moderato-dev/ui/package.json", PackageJson("0.1.0"));

        FrameworkConventions.VersionsMatch(_root);
    }

    [Fact]
    public void A_project_without_a_moderato_sdk_version_in_global_json_fails()
    {
        Write("global.json", """{ "sdk": { "version": "11.0.100" } }""");

        var message = Violations.Of(() => FrameworkConventions.VersionsMatch(_root));

        Assert.Contains("global.json", message, StringComparison.Ordinal);
    }
}
