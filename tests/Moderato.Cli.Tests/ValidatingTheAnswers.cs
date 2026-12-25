using System.Text.Json.Nodes;

namespace Moderato.Cli.Tests;

public sealed class ValidatingTheAnswers
{
    private static readonly string[] CheckedTypes = ["string", "boolean"];

    // Answers with a sign-in make the choices about tenants too, unless the test does: all are required.
    private static IReadOnlyList<string> Validate(string json, bool isComplete = true)
    {
        var answers = JsonNode.Parse(json)!.AsObject();
        if (answers.ContainsKey("auth") && !answers.ContainsKey("singleTenant"))
        {
            answers.TryAdd("tenantResolvers", "path");
            answers.TryAdd("tenantCatalog", "configuration");
            answers.TryAdd("userScope", (string?)answers["auth"] == "local" ? "per-tenant" : "provider");
        }

        return AppSchema.Load().Validate(answers, isComplete);
    }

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
    [InlineData("fake")]
    [InlineData("oidc")]
    public void AI_clients_use_an_app_that_keeps_its_users(string auth) =>
        Assert.Empty(
            Validate($$"""{ "name": "Ticketing", "auth": "{{auth}}", "userScope": "per-tenant", "mcp": true }"""));

    [Theory]
    [InlineData("""{ "name": "Ticketing", "auth": "fake", "mcp": true }""")]
    [InlineData("""{ "name": "Ticketing", "auth": "local", "mcp": true }""")]
    public void AI_clients_need_the_users_of_the_app(string answers) =>
        Assert.Equal(
            ["mcp: needs the app's own users: --user-scope per-tenant with --auth fake or oidc"],
            Validate(answers));

    [Fact]
    public void A_single_tenant_app_hears_why_it_cannot_have_AI_clients_yet_and_how_to_add_them() =>
        Assert.Equal(
            [
                "mcp: not generated for one organisation (--single-tenant), whose app keeps no users yet. Leave it out "
                + "and add it by hand: the page Moderato.AspNetCore.Mcp.AddByHand of the packages skill "
                + "(moderato-dotnet plugin)",
            ],
            Validate("""{ "name": "Ticketing", "auth": "fake", "singleTenant": true, "mcp": true }"""));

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

    [Theory]
    [InlineData("path")]
    [InlineData("path,subdomain,header,session,claim")]
    public void Tenant_resolvers_are_one_or_more_of_the_known_ones(string resolvers) =>
        Assert.Empty(Validate($$"""{ "name": "Ticketing", "auth": "fake", "tenantResolvers": "{{resolvers}}" }"""));

    [Theory]
    [InlineData("")]
    [InlineData("query")]
    [InlineData("path,path")]
    [InlineData("path, header")]
    public void Other_tenant_resolvers_are_refused(string resolvers) =>
        Assert.Single(Validate($$"""{ "name": "Ticketing", "auth": "fake", "tenantResolvers": "{{resolvers}}" }"""));

    [Theory]
    [InlineData("\"none\"")]
    [InlineData("\"oidc\", \"apiAuth\": \"bearer\"")]
    public void The_session_names_no_tenant_without_the_cookie_BFF(string auth) => Assert.Equal(
        ["tenantResolvers: 'session' needs the cookie BFF (not --auth none or --api-auth bearer)"],
        Validate($$"""{ "name": "Ticketing", "auth": {{auth}}, "tenantResolvers": "header,session" }"""));

    [Fact]
    public void A_single_tenant_app_needs_no_tenant_resolvers() =>
        Assert.Empty(Validate("""{ "name": "Ticketing", "auth": "fake", "singleTenant": true }"""));

    [Fact]
    public void An_app_with_tenants_chooses_how_they_are_named_where_they_live_and_who_keeps_the_users() =>
        Assert.Equal(
        [
            "tenantResolvers: required; pass --tenant-resolvers, such as path or path,header or session, "
                + "or --single-tenant",
            "tenantCatalog: required; pass --tenant-catalog configuration|database, or --single-tenant",
            "userScope: required; pass --user-scope per-tenant|provider, or --single-tenant",
        ], Validate("""{ "name": "Ticketing", "auth": "fake", "singleTenant": false }"""));

    [Theory]
    [InlineData("\"none\"")]
    [InlineData("\"windows\"")]
    [InlineData("\"oidc\", \"apiAuth\": \"bearer\"")]
    public void The_app_keeps_no_users_without_a_sign_in_that_stores_them(string auth) => Assert.Equal(
        ["userScope: 'per-tenant' needs the cookie BFF with --auth fake, oidc or local"],
        Validate($$"""{ "name": "Ticketing", "auth": {{auth}}, "userScope": "per-tenant" }"""));

    [Fact]
    public void Local_accounts_are_not_users_of_the_identity_provider() => Assert.Equal(
        ["userScope: 'provider' does not go with --auth local, whose accounts are in the app"],
        Validate("""{ "name": "Ticketing", "auth": "local", "userScope": "provider" }"""));

    [Fact]
    public void A_single_tenant_app_refuses_tenants_and_tenant_resolvers() => Assert.Equal(
        ["tenants: leave it out, singleTenant is true", "tenantResolvers: leave it out, singleTenant is true"],
        Validate(
            """
            { "name": "Ticketing", "auth": "fake", "singleTenant": true, "tenants": "contoso",
              "tenantResolvers": "path" }
            """));

    [Fact]
    public void A_missing_required_value_fails_only_complete_answers()
    {
        Assert.Equal(
        [
            "name: required",
            "auth: required; pass --auth fake|oidc|windows|local|none",
            "tenantResolvers: required; pass --tenant-resolvers, such as path or path,header or session, "
                + "or --single-tenant",
            "tenantCatalog: required; pass --tenant-catalog configuration|database, or --single-tenant",
            "userScope: required; pass --user-scope per-tenant|provider, or --single-tenant",
        ], Validate("{}"));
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

        string[] propertyKeywords = ["type", "description", "default", "enum", "pattern", "examples"];
        foreach (var (name, property) in root["properties"]!.AsObject())
        {
            Assert.All(
                property!.AsObject().Select(k => k.Key).Where(k => !k.StartsWith("x-", StringComparison.Ordinal)),
                k => Assert.Contains(k, propertyKeywords));
            Assert.Contains((string?)property["type"], CheckedTypes);
            foreach (var example in property["examples"]?.AsArray() ?? [])
                Assert.Null(AppSchema.Load().Find(name)!.Problem(example));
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
        var answers = new JsonObject
        {
            ["name"] = "Ticketing",
            ["auth"] = "fake",
            ["tenantResolvers"] = "path",
            ["tenantCatalog"] = "configuration",
            ["userScope"] = "provider",
            [property] = folder,
        };

        Assert.Single(AppSchema.Load().Validate(answers, isComplete: true));
    }
}
