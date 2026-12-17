using System.Text.Json.Nodes;

namespace Moderato.Cli.Tests;

public sealed class ValidatingTheAnswers
{
    private static IReadOnlyList<string> Validate(string json, bool isComplete = true) =>
        AppSchema.Load().Validate(JsonNode.Parse(json)!.AsObject(), isComplete);

    [Fact]
    public void Complete_answers_in_the_schema_are_valid()
    {
        Assert.Empty(Validate("""{ "$schema": "moderato-app.schema.json", "name": "Ticketing", "worker": true, "hosting": "container-apps" }"""));
    }

    [Fact]
    public void An_unknown_property_is_named()
    {
        Assert.Equal(["unknown property 'colour'"], Validate("""{ "name": "Ticketing", "colour": "red" }"""));
    }

    [Fact]
    public void A_value_of_the_wrong_type_is_named()
    {
        Assert.Equal(["worker: expected a boolean"], Validate("""{ "name": "Ticketing", "worker": "yes" }"""));
    }

    [Fact]
    public void A_value_outside_the_enum_lists_the_allowed_values()
    {
        Assert.Equal(["hosting: 'heroku' is not one of undecided, app-service, container-apps, functions"],
            Validate("""{ "name": "Ticketing", "hosting": "heroku" }"""));
    }

    [Fact]
    public void A_value_that_misses_the_pattern_shows_the_pattern()
    {
        Assert.Equal(["name: 'ticketing app' does not match ^[A-Z][A-Za-z0-9]*$"], Validate("""{ "name": "ticketing app" }"""));
    }

    [Fact]
    public void A_missing_required_value_fails_only_complete_answers()
    {
        Assert.Equal(["name: required"], Validate("{}"));
        Assert.Empty(Validate("{}", isComplete: false));
    }

    [Fact]
    public void The_schema_uses_only_the_keywords_the_validator_checks()
    {
        string[] checkedKeywords = ["type", "description", "default", "enum", "pattern"];
        foreach (var property in AppSchema.Load().Properties)
        {
            var keywords = JsonNode.Parse(AppSchema.Load().Text)!["properties"]![property.Name]!.AsObject()
                .Select(k => k.Key).Where(k => !k.StartsWith("x-", StringComparison.Ordinal));
            Assert.All(keywords, k => Assert.Contains(k, checkedKeywords));
        }
    }
}
