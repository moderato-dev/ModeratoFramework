using System.Text.Json.Nodes;

namespace Moderato.Cli.Tests;

public sealed class PlanningTheStart
{
    private static readonly string Output = Path.Combine(Path.GetTempPath(), "Ticketing");

    private static string[] Plan(string answers, string version = "1.4.0", bool isBuildIncluded = true)
    {
        var given = JsonNode.Parse(answers)!.AsObject();
        if (!given.ContainsKey("singleTenant"))
        {
            given.TryAdd("tenantResolvers", "path");
            given.TryAdd("tenantCatalog", "configuration");
            given.TryAdd("userScope", "provider");
        }

        var resolved = Answers.Resolve(AppSchema.Load(), given, prompter: null);
        return [
            .. StartPlan.Create(resolved, new StartSettings(Output, version, isBuildIncluded)).Select(
                step => step.Describe(Output))
        ];
    }

    [Fact]
    public void The_plan_installs_the_templates_of_the_tool_version_generates_configures_and_builds_in_this_order()
    {
        Assert.Equal(
        [
            "dotnet new install Moderato.Templates::1.4.0 --force",
            "dotnet new moderato-app -n Ticketing -o .moderato-new --moderato-version 1.4.0 --auth fake "
            + "--tenant-resolvers path --tenant-catalog configuration --user-scope provider",
            "move the generated files from .moderato-new into . (an existing README or LICENSE is kept)",
            "write .claude/settings.json: marketplace github moderato-dev/ModeratoFramework at v1.4.0, plugin moderato",
            "fill the choices in CLAUDE.md",
            "dotnet build Ticketing.slnx",
            "pnpm install --no-frozen-lockfile",
            "pnpm api:generate",
            "pnpm build",
        ], Plan("""{ "name": "Ticketing", "auth": "fake" }"""));
    }

    [Fact]
    public void Template_parameters_become_dotnet_new_options_and_a_local_feed_is_also_the_templates_source()
    {
        var plan = Plan(
            """
            { "name": "Ticketing", "auth": "none", "worker": true, "localFeed": "/packs/nuget", "localJs": "/packs/npm" }
            """);

        Assert.Equal("dotnet new install Moderato.Templates::1.4.0 --force --add-source /packs/nuget", plan[0]);
        Assert.Equal(
            "dotnet new moderato-app -n Ticketing -o .moderato-new --moderato-version 1.4.0 --worker --auth none "
            + "--tenant-resolvers path --tenant-catalog configuration --user-scope provider "
            + "--local-feed /packs/nuget --local-js /packs/npm",
            plan[1]);
    }

    [Fact]
    public void The_chosen_adapters_become_the_jobs_and_messaging_options_of_the_template()
    {
        var plan =
            Plan("""{ "name": "Ticketing", "auth": "fake", "jobs": "hangfire", "messaging": "azureservicebus" }""");

        Assert.Contains("--jobs hangfire --messaging azureservicebus", plan[1], StringComparison.Ordinal);
    }

    [Fact]
    public void AI_clients_are_an_option_of_the_template_that_is_left_out_unless_chosen()
    {
        const string app = """{ "name": "Ticketing", "auth": "fake", "userScope": "per-tenant" }""";

        Assert.DoesNotContain("--mcp", Plan(app)[1], StringComparison.Ordinal);
        Assert.Contains(
            "--mcp",
            Plan(app.Replace(" }", ", \"mcp\": true }", StringComparison.Ordinal))[1],
            StringComparison.Ordinal);
    }

    [Fact]
    public void The_tenants_become_the_tenants_option_of_the_template()
    {
        var plan = Plan("""{ "name": "Ticketing", "auth": "fake", "tenants": "contoso,fabrikam" }""");

        Assert.Contains("--tenants contoso,fabrikam", plan[1], StringComparison.Ordinal);
    }

    [Fact]
    public void A_single_tenant_app_gets_single_tenant_modules()
    {
        var plan = Plan("""{ "name": "Ticketing", "auth": "fake", "singleTenant": true, "modules": "Catalog" }""");

        Assert.EndsWith("--auth fake --single-tenant", plan[1], StringComparison.Ordinal);
        Assert.Equal("dotnet new moderato-module -n Catalog --app Ticketing --single-tenant", plan[3]);
    }

    [Fact]
    public void The_languages_become_the_languages_option_of_the_template()
    {
        var plan = Plan("""{ "name": "Ticketing", "auth": "fake", "languages": "en,fr" }""");

        Assert.Contains("--languages en,fr", plan[1], StringComparison.Ordinal);
    }

    [Fact]
    public void With_other_languages_and_the_build_the_locale_files_are_written_right_after_the_dotnet_build()
    {
        var plan = Plan("""{ "name": "Ticketing", "auth": "fake", "languages": "en,fr" }""");

        var build = Array.IndexOf(plan, "dotnet build Ticketing.slnx");
        Assert.Equal("MODERATO_WRITE_LOCALES=1 dotnet test --project tests/Ticketing.ConventionTests", plan[build + 1]);
    }

    [Fact]
    public void With_modules_and_other_languages_one_test_run_writes_the_topology_and_the_locale_files()
    {
        var plan = Plan("""{ "name": "Ticketing", "auth": "fake", "modules": "Catalog", "languages": "fr" }""");

        var build = Array.IndexOf(plan, "dotnet build Ticketing.slnx");
        Assert.Equal(
            "MODERATO_WRITE_EMULATOR_CONFIG=compose/servicebus-emulator.json MODERATO_WRITE_LOCALES=1 dotnet test "
            + "--project tests/Ticketing.ConventionTests",
            plan[build + 1]);
        Assert.Equal("pnpm install --no-frozen-lockfile", plan[build + 2]);
    }

    [Fact]
    public void With_the_default_languages_the_locale_files_are_not_written()
    {
        Assert.DoesNotContain(
            Plan("""{ "name": "Ticketing", "auth": "fake", "modules": "Catalog", "languages": "en,nl" }"""),
            step => step.Contains("MODERATO_WRITE_LOCALES", StringComparison.Ordinal));
    }

    [Fact]
    public void Each_module_is_generated_in_order_after_the_files_are_moved()
    {
        var plan =
            Plan("""{ "name": "Ticketing", "auth": "fake", "modules": "Catalog,Orders" }""", isBuildIncluded: false);

        Assert.Equal(
        [
            "dotnet new moderato-module -n Catalog --app Ticketing",
            "dotnet new moderato-module -n Orders --app Ticketing",
            "write .claude/settings.json: marketplace github moderato-dev/ModeratoFramework at v1.4.0, plugin moderato",
        ], plan[3..6]);
        Assert.StartsWith("move the generated files", plan[2], StringComparison.Ordinal);
        Assert.DoesNotContain("--modules", plan[1], StringComparison.Ordinal);
    }

    [Fact]
    public void With_modules_and_the_build_the_emulator_topology_is_regenerated_right_after_the_dotnet_build()
    {
        var plan = Plan("""{ "name": "Ticketing", "auth": "fake", "modules": "Catalog" }""");

        var build = Array.IndexOf(plan, "dotnet build Ticketing.slnx");
        Assert.Equal(
            "MODERATO_WRITE_EMULATOR_CONFIG=compose/servicebus-emulator.json dotnet test --project "
            + "tests/Ticketing.ConventionTests",
            plan[build + 1]);
        Assert.Equal("pnpm install --no-frozen-lockfile", plan[build + 2]);
    }

    [Fact]
    public void Without_modules_or_without_the_build_the_topology_is_not_regenerated()
    {
        Assert.DoesNotContain(
            Plan("""{ "name": "Ticketing", "auth": "fake" }"""),
            step => step.Contains("MODERATO_WRITE_EMULATOR_CONFIG", StringComparison.Ordinal));
        Assert.DoesNotContain(
            Plan("""{ "name": "Ticketing", "auth": "fake", "modules": "Catalog" }""", isBuildIncluded: false),
            step => step.Contains("MODERATO_WRITE_EMULATOR_CONFIG", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("fake")]
    [InlineData("windows")]
    public void The_generate_step_passes_auth_to_the_template(string auth)
    {
        Assert.Contains(
            $" --auth {auth} ",
            Plan($$"""{ "name": "Ticketing", "auth": "{{auth}}" }""")[1],
            StringComparison.Ordinal);
    }

    [Fact]
    public void Without_the_build_the_plan_ends_after_the_files()
    {
        Assert.Equal(
            "fill the choices in CLAUDE.md",
            Plan("""{ "name": "Ticketing", "auth": "fake" }""", isBuildIncluded: false)[^1]);
    }

    [Fact]
    public void The_development_version_writes_the_marketplace_without_a_ref()
    {
        Assert.Contains(
            "write .claude/settings.json: marketplace github moderato-dev/ModeratoFramework (no ref: development "
            + "version), plugin moderato",
            Plan("""{ "name": "Ticketing" }""", version: "0.0.0-dev"));
    }

    [Fact]
    public void The_same_answers_give_the_same_plan()
    {
        Assert.Equal(
            Plan("""{ "name": "Ticketing", "worker": true }"""),
            Plan("""{ "worker": true, "name": "Ticketing" }"""));
    }
}
