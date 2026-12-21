using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.Localization.Tests;

/// <summary>
/// Resources: this assembly's <c>locales/en.json</c> (base), <c>nl.json</c>, <c>nl-BE.json</c>, <c>fr.json</c>.
/// </summary>
public sealed class LocalizingAString
{
    private readonly RecordingLogger<JsonStringLocalizerFactory> _logger = new();

    [Theory]
    [InlineData("en", "Hello Ann, you have 1 message.")]
    [InlineData("nl", "Hallo Ann, u hebt 1 bericht.")]
    [InlineData("fr", "Bonjour Ann, vous avez 1 message.")]
    public void Positional_arguments_fill_numbered_placeholders(string culture, string expected)
    {
        var localizer = CreateLocalizer();

        var text = InCulture(culture, () => localizer["inbox.summary", "Ann", 1]);

        Assert.Equal(expected, text.Value);
        Assert.False(text.ResourceNotFound);
    }

    [Fact]
    public void A_dictionary_argument_fills_named_placeholders()
    {
        var localizer = CreateLocalizer();
        var arguments = new Dictionary<string, object?> { ["maximum"] = 5, ["actual"] = 6 };

        var text = InCulture("nl", () => localizer["accounts.max-reached", arguments]);

        Assert.Equal("Maximaal 5 rekeningen; u hebt er 6.", text.Value);
    }

    [Fact]
    public void Regional_culture_uses_its_own_file_first()
    {
        var localizer = CreateLocalizer();

        var text = InCulture("nl-BE", () => localizer["inbox.summary", "Ann", 2]);

        Assert.Equal("Dag Ann, ge hebt 2 berichten.", text.Value);
    }

    [Fact]
    public void Regional_culture_falls_back_to_its_language()
    {
        var localizer = CreateLocalizer();

        var text = InCulture("nl-BE", () => localizer["overlay.replaced"]);

        Assert.Equal("Tekst uit de build.", text.Value);
    }

    [Theory]
    [InlineData("nl-BE")]
    [InlineData("de-DE")]
    [InlineData("")]
    public void Language_without_the_key_falls_back_to_the_base_language(string culture)
    {
        var localizer = CreateLocalizer();

        var text = InCulture(culture, () => localizer["fallback.base-only"]);

        Assert.Equal("Only in the base language.", text.Value);
        Assert.False(text.ResourceNotFound);
    }

    [Fact]
    public void Base_language_is_configurable()
    {
        var localizer = CreateLocalizer(options => options.BaseLanguage = "fr");

        var text = InCulture("de", () => localizer["fallback.base-only"]);

        Assert.Equal("Seulement en anglais.", text.Value);
    }

    [Fact]
    public void Missing_key_returns_the_key_and_is_marked_not_found()
    {
        var localizer = CreateLocalizer();

        var text = InCulture("nl", () => localizer["does.not-exist"]);

        Assert.Equal("does.not-exist", text.Name);
        Assert.Equal("does.not-exist", text.Value);
        Assert.True(text.ResourceNotFound);
    }

    [Fact]
    public void Missing_key_is_logged_once()
    {
        var localizer = CreateLocalizer();

        _ = InCulture("nl", () => localizer["does.not-exist"]);
        _ = InCulture("fr", () => localizer["does.not-exist", 1]);

        var entry = Assert.Single(_logger.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("does.not-exist", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Overlay_directory_overrides_keys_at_runtime()
    {
        using var overlay = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(overlay.Path, "nl.json"), """{ "overlay.replaced": "Tekst uit de overlay." }""");
        var localizer = CreateLocalizer(options => options.OverlayDirectory = overlay.Path);

        Assert.Equal("Tekst uit de overlay.", InCulture("nl", () => localizer["overlay.replaced"]).Value);
        Assert.Equal("Text from the build.", InCulture("en", () => localizer["overlay.replaced"]).Value);
        Assert.Equal("Hallo Ann, u hebt 1 bericht.", InCulture("nl", () => localizer["inbox.summary", "Ann", 1]).Value);
    }

    [Fact]
    public void Overlay_can_add_a_language()
    {
        using var overlay = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(overlay.Path, "de.json"), """{ "overlay.replaced": "Text aus dem Overlay." }""");
        var localizer = CreateLocalizer(options => options.OverlayDirectory = overlay.Path);

        Assert.Equal("Text aus dem Overlay.", InCulture("de-AT", () => localizer["overlay.replaced"]).Value);
    }

    [Fact]
    public void Missing_overlay_directory_is_ignored()
    {
        var localizer = CreateLocalizer(
            options => options.OverlayDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));

        Assert.Equal("Tekst uit de build.", InCulture("nl", () => localizer["overlay.replaced"]).Value);
    }

    [Fact]
    public void Invalid_message_in_an_overlay_is_shown_unformatted_and_logged()
    {
        using var overlay = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(overlay.Path, "nl.json"), """{ "overlay.replaced": "Kapot {bericht" }""");
        var localizer = CreateLocalizer(options => options.OverlayDirectory = overlay.Path);

        var text = InCulture("nl", () => localizer["overlay.replaced"]);

        Assert.Equal("Kapot {bericht", text.Value);
        Assert.False(text.ResourceNotFound);
        Assert.Contains(
            _logger.Entries,
            entry => entry.Level == LogLevel.Warning && entry.Message.Contains(
                "overlay.replaced",
                StringComparison.Ordinal));
    }

    [Fact]
    public void All_strings_of_a_culture_include_its_parents_when_asked()
    {
        var localizer = CreateLocalizer();

        var own = InCulture(
            "nl-BE",
            () => localizer.GetAllStrings(includeParentCultures: false).Select(text => text.Name).ToList());
        var all = InCulture(
            "nl-BE",
            () => localizer.GetAllStrings(includeParentCultures: true).Select(text => text.Name).ToList());

        Assert.Equal(["inbox.summary"], own);
        Assert.Contains("fallback.base-only", all);
        Assert.Equal(all.Count, all.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Metadata_entries_are_not_translations()
    {
        var localizer = CreateLocalizer();

        var names = InCulture(
            "en",
            () => localizer.GetAllStrings(includeParentCultures: false).Select(text => text.Name).ToList());

        Assert.DoesNotContain(names, name => name.StartsWith('@', StringComparison.Ordinal));
        Assert.True(InCulture("en", () => localizer["@accounts.max-reached"]).ResourceNotFound);
    }

    [Fact]
    public void Every_resource_source_gets_the_same_key_space()
    {
        var factory = CreateFactory();

        var byType = factory.Create(typeof(LocalizingAString));
        var byName = factory.Create("Anything", "Anywhere");

        Assert.Equal(
            InCulture("nl", () => byType["overlay.replaced"].Value),
            InCulture("nl", () => byName["overlay.replaced"].Value));
    }

    [Fact]
    public void Registering_an_assembly_twice_loads_it_once()
    {
        var localizer = CreateLocalizer(options => options.AddResources(typeof(LocalizingAString).Assembly));

        Assert.Equal("Tekst uit de build.", InCulture("nl", () => localizer["overlay.replaced"]).Value);
    }

    private IStringLocalizer CreateLocalizer(Action<ModeratoLocalizationOptions>? configure = null) =>
        CreateFactory(configure).Create(typeof(LocalizingAString));

    private JsonStringLocalizerFactory CreateFactory(Action<ModeratoLocalizationOptions>? configure = null)
    {
        var options = new ModeratoLocalizationOptions().AddResources(typeof(LocalizingAString).Assembly);
        configure?.Invoke(options);
        return new JsonStringLocalizerFactory(Options.Create(options), _logger);
    }

    private static T InCulture<T>(string culture, Func<T> action)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            return action();
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("moderato-localization-").FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
