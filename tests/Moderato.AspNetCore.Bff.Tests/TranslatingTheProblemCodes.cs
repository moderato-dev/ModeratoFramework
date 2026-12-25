using System.Reflection;
using System.Text.Json;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>Every problem code of the BFF has a text in the four languages of the framework.</summary>
public sealed class TranslatingTheProblemCodes
{
    [Theory]
    [InlineData("en")]
    [InlineData("nl")]
    [InlineData("fr")]
    [InlineData("de")]
    public void Every_code_has_a_text(string language)
    {
        using var stream = typeof(BffProblemCodes).Assembly.GetManifestResourceStream($"locales/{language}.json");
        var texts = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(stream!)!;
        var codes = typeof(BffProblemCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (string)field.GetRawConstantValue()!);

        Assert.Equal(codes.Order(), texts.Keys.Where(key => key[0] != '@').Order());
        Assert.All(codes, code => Assert.False(string.IsNullOrWhiteSpace(texts[code].GetString())));
    }

    [Fact]
    public async Task The_answer_is_in_the_language_of_the_browser()
    {
        await using var app = await BffApp.StartAsync();
        using var browser = app.CreateBrowser();

        using var response = await browser.NavigateAsync("/bff/login?scheme=unknown");

        var text = (await response.JsonAsync()).GetProperty("detail").GetString();
        Assert.Equal("The app does not know this way to sign in.", text);
    }
}
