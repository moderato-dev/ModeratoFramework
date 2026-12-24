using System.Text.Json.Nodes;

namespace Moderato.Cli.Tests;

public sealed class ValidatingTheAnswers
{
    private static readonly string[] CheckedTypes = ["string", "boolean"];

    private static IReadOnlyList<string> Validate(string json, bool isComplete = true) =>
        AppSchema.Load().Validate(JsonNode.Parse(json)!.AsObject(), isComplete);

    [Fact]
    public void Complete_answers_in_the_schema_are_valid()
    {
        Assert.Empty(
            Validate(
                """
                { "$schema": "moderato-app.schema.json", "name": "Ticketing", "auth": "fake", "worker": true, "hosting": "container-apps" }
                """));
    }

    [Fact]
    public void An_unknown_property_is_named()
    {
        Assert.Equal(
            ["unknown property 'colour'"],
            Validate("""{ "name": "Ticketing", "auth": "fake", "colour": "red" }"""));
    }

    [Fact]
    public void A_value_of_the_wrong_type_is_named()
    {
        Assert.Equal(
            ["worker: expected a boolean"],
            Validate("""{ "name": "Ticketing", "auth": "fake", "worker": "yes" }"""));
    }

    [Fact]
    public void A_value_outside_the_enum_lists_the_allowed_values()
    {
        Assert.Equal(["hosting: 'heroku' is not one of undecided, app-service, container-apps, functions"],
            Validate("""{ "name": "Ticketing", "auth": "fake", "hosting": "heroku" }"""));
    }

    [Theory]
    [InlineData("contoso,fabrikam")]
    [InlineData("contoso")]
    public void Tenants_are_a_comma_separated_list_of_lowercase_slugs(string tenants)
    {
        Assert.Empty(Validate($$"""{ "name": "Ticketing", "auth": "fake", "tenants": "{{tenants}}" }"""));
    }

    [Theory]
    [InlineData("Contoso")]
    [InlineData("contoso,")]
    [InlineData("1contoso")]
    [InlineData("t1,t2,t3,t4,t5,t6,t7,t8,t9,t10,t11")]
    public void A_tenant_slug_that_is_not_lowercase_letters_digits_and_hyphens_or_an_eleventh_is_refused(string tenants)
    {
        Assert.Single(Validate($$"""{ "name": "Ticketing", "auth": "fake", "tenants": "{{tenants}}" }"""));
    }

    [Theory]
    [InlineData("en,nl")]
    [InlineData("fr")]
    [InlineData("nl,en,fr-BE")]
    public void Languages_are_a_comma_separated_list_of_language_tags_base_first(string languages)
    {
        Assert.Empty(Validate($$"""{ "name": "Ticketing", "auth": "fake", "languages": "{{languages}}" }"""));
    }

    [Theory]
    [InlineData("EN")]
    [InlineData("en,")]
    [InlineData("en_US")]
    [InlineData("english")]
    public void A_language_that_is_not_a_language_tag_is_refused(string languages)
    {
        Assert.Single(Validate($$"""{ "name": "Ticketing", "auth": "fake", "languages": "{{languages}}" }"""));
    }

    [Fact]
    public void A_language_listed_twice_is_refused()
    {
        Assert.Equal(
            ["languages: 'en' is listed twice"],
            Validate("""{ "name": "Ticketing", "auth": "fake", "languages": "en,nl,en" }"""));
    }

    [Fact]
    public void A_tenant_listed_twice_is_refused()
    {
        Assert.Equal(
            ["tenants: 'contoso' is listed twice"],
            Validate("""{ "name": "Ticketing", "auth": "fake", "tenants": "contoso,fabrikam,contoso" }"""));
    }

    [Fact]
    public void Modules_are_a_comma_separated_list_of_pascal_case_names()
    {
        Assert.Empty(Validate("""{ "name": "Ticketing", "auth": "fake", "modules": "Catalog,Orders" }"""));
        Assert.Single(Validate("""{ "name": "Ticketing", "auth": "fake", "modules": "catalog" }"""));
    }

    [Fact]
    public void A_module_listed_twice_is_refused()
    {
        Assert.Equal(
            ["modules: 'Catalog' is listed twice"],
            Validate("""{ "name": "Ticketing", "auth": "fake", "modules": "Catalog,Catalog" }"""));
    }

    [Theory]
    [InlineData("Ticketing,Orders", "Ticketing")]
    [InlineData("Audit", "Audit")]
    public void A_module_named_like_the_app_or_Audit_is_refused(string modules, string name)
    {
        Assert.Equal(
            [$"modules: '{name}' is the name of the app or a framework module"],
            Validate($$"""{ "name": "Ticketing", "auth": "fake", "modules": "{{modules}}" }"""));
    }

    [Fact]
    public void A_value_that_misses_the_pattern_shows_the_pattern()
    {
        Assert.Equal(
            ["name: 'ticketing app' does not match ^[A-Z][A-Za-z0-9]*$"],
            Validate("""{ "name": "ticketing app", "auth": "fake" }"""));
    }

    [Fact]
    public void A_missing_required_value_fails_only_complete_answers()
    {
        Assert.Equal(["name: required", "auth: required; pass --auth fake|oidc|windows|local|none"], Validate("{}"));
        Assert.Empty(Validate("{}", isComplete: false));
    }

    [Fact]
    public void The_schema_uses_only_the_keywords_and_types_the_validator_checks()
    {
        var root = JsonNode.Parse(AppSchema.Load().Text)!.AsObject();
        string[] rootKeywords =
            ["$schema", "$id", "title", "description", "type", "additionalProperties", "required", "properties"];
        Assert.All(root.Select(k => k.Key), k => Assert.Contains(k, rootKeywords));
        Assert.Equal("object", (string?)root["type"]);
        Assert.False((bool)root["additionalProperties"]!);

        string[] propertyKeywords = ["type", "description", "default", "enum", "pattern"];
        foreach (var (name, property) in root["properties"]!.AsObject())
        {
            Assert.All(
                property!.AsObject().Select(k => k.Key).Where(k => !k.StartsWith("x-", StringComparison.Ordinal)),
                k => Assert.Contains(k, propertyKeywords));
            Assert.Contains((string?)property["type"], CheckedTypes);
            if (property["default"] is { } fallback)
                Assert.Null(AppSchema.Load().Find(name)!.Problem(fallback));
        }
    }

    [Theory]
    [InlineData("localFeed", "/packs/\"nuget")]
    [InlineData("localFeed", "/packs/<nuget>")]
    [InlineData("localFeed", "/packs/nuget/")]
    [InlineData("localJs", "/packs/npm&more")]
    public void A_local_feed_that_would_break_the_generated_files_is_refused(string property, string folder)
    {
        var answers = new JsonObject { ["name"] = "Ticketing", ["auth"] = "fake", [property] = folder };

        Assert.Single(AppSchema.Load().Validate(answers, isComplete: true));
    }
}
