using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Moderato.Localization.Catalog;

namespace Moderato.Localization.Tests;

/// <summary>How locale files of the framework, the modules and the overlay combine into one key space.</summary>
public sealed class BuildingTheCatalog
{
    [Fact]
    public void The_same_key_in_two_modules_is_rejected()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Load(
            Module("Banking", "en", """{ "shared.key": "A" }"""),
            Module("Payments", "en", """{ "shared.key": "B" }""")));

        Assert.Contains("shared.key", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Banking", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Payments", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_module_overrides_a_framework_text()
    {
        var catalog = Load(
            new LocaleSource("Moderato.Localization", "en", Open("""{ "concurrency.conflict": "Framework text." }"""), LocaleSourceKind.Framework),
            Module("Banking", "en", """{ "concurrency.conflict": "Banking text." }"""));

        Assert.Equal("Banking text.", catalog.Find("concurrency.conflict", CultureInfo.GetCultureInfo("en"))!.Pattern);
    }

    [Fact]
    public void Language_tags_are_case_insensitive()
    {
        var catalog = Load(Module("Banking", "en", """{ "a": "base" }"""), Module("Banking", "NL-be", """{ "a": "Vlaams" }"""));

        Assert.Equal("Vlaams", catalog.Find("a", CultureInfo.GetCultureInfo("nl-BE"))!.Pattern);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""{ "a": { "nested": "x" } }""")]
    [InlineData("""{ "a": 1 }""")]
    [InlineData("not json")]
    public void A_file_that_is_not_a_flat_object_of_strings_is_rejected(string json)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Load(Module("Banking", "en", json)));

        Assert.Contains("Banking", exception.Message, StringComparison.Ordinal);
    }

    private static MessageCatalog Load(params LocaleSource[] sources) =>
        MessageCatalog.Load(sources, "en", NullLogger.Instance);

    private static LocaleSource Module(string origin, string language, string json) =>
        new(origin, language, Open(json), LocaleSourceKind.Module);

    private static Func<Stream> Open(string json) => () => new MemoryStream(Encoding.UTF8.GetBytes(json));
}
