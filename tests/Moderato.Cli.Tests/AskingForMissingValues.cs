using System.Text.Json.Nodes;

namespace Moderato.Cli.Tests;

public sealed class AskingForMissingValues
{
    private static (JsonObject Answers, string Shown) Ask(string given, string typed)
    {
        using var output = new StringWriter();
        var prompter = new Prompter(new StringReader(typed), output);
        var answers = Answers.Resolve(AppSchema.Load(), JsonNode.Parse(given)!.AsObject(), prompter);
        return (answers, output.ToString());
    }

    [Fact]
    public void Only_the_missing_asked_values_are_prompted_in_schema_order()
    {
        // Given: name and worker. Asked: description, jobs, messaging, hosting, auth, apiAuth, singleTenant,
        // tenants, tenantResolvers, tenantCatalog, userScope, mcp, languages, timeZone, tickets, ticketKey, modules.
        var (answers, shown) = Ask(
            """{ "name": "Ticketing", "worker": true }""",
            "Help desk.\nhangfire\n\ncontainer-apps\nfake\n\n\n\npath\ndatabase\nper-tenant\ny\n\n\n\n");

        Assert.DoesNotContain(
            "name",
            shown.Split('\n').Where(l => l.EndsWith(": ", StringComparison.Ordinal)).Select(l => l.Split(' ')[0]));
        Assert.Equal("Help desk.", (string?)answers["description"]);
        Assert.Equal("container-apps", (string?)answers["hosting"]);
        Assert.Equal("fake", (string?)answers["auth"]);
        Assert.Equal("path", (string?)answers["tenantResolvers"]);
        Assert.Equal(("database", "per-tenant"), ((string?)answers["tenantCatalog"], (string?)answers["userScope"]));
        Assert.True((bool)answers["mcp"]!);
        Assert.True((bool)answers["worker"]!);
        Assert.Equal(("hangfire", "inprocess"), ((string?)answers["jobs"], (string?)answers["messaging"]));
        Assert.Equal("", (string?)answers["localFeed"]);
        Assert.DoesNotContain("localFeed", shown, StringComparison.Ordinal);
    }

    [Fact]
    public void A_single_tenant_app_is_not_asked_about_tenants()
    {
        var (answers, shown) = Ask(
            """{ "name": "Ticketing", "worker": false, "auth": "fake" }""",
            "Help desk.\n\n\n\n\ny\n");

        Assert.True((bool)answers["singleTenant"]!);
        Assert.Null(answers["tenantResolvers"]);
        Assert.DoesNotContain("\ntenants", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("tenantResolvers (", shown, StringComparison.Ordinal);
        Assert.DoesNotContain("\ntenantResolvers:", shown, StringComparison.Ordinal);
    }

    [Fact]
    public void An_invalid_answer_is_explained_and_asked_again()
    {
        var (answers, shown) = Ask(
            """
            { "description": "x", "worker": false, "jobs": "inmemory", "messaging": "inprocess", "hosting": "undecided",
              "auth": "fake", "singleTenant": false, "tenantResolvers": "path",
              "tenantCatalog": "database", "userScope": "provider", "timeZone": "", "tickets": "undecided", "ticketKey": "" }
            """,
            "ticketing app\nTicketing\n");

        Assert.Contains("name: 'ticketing app' does not match", shown, StringComparison.Ordinal);
        Assert.Equal("Ticketing", (string?)answers["name"]);
    }

    [Fact]
    public void A_yes_no_question_takes_y_and_n()
    {
        var (answers, _) = Ask(
            """
            { "name": "Ticketing", "description": "x", "jobs": "inmemory", "messaging": "inprocess", "hosting": "undecided",
              "auth": "fake", "singleTenant": false, "tenantResolvers": "path",
              "tenantCatalog": "database", "userScope": "provider", "timeZone": "", "tickets": "undecided", "ticketKey": "" }
            """,
            "y\n");

        Assert.True((bool)answers["worker"]!);
    }

    [Fact]
    public void Without_a_prompter_missing_values_take_their_defaults_and_nothing_is_read()
    {
        var answers = Answers.Resolve(AppSchema.Load(), new JsonObject { ["name"] = "Ticketing" }, prompter: null);

        Assert.False((bool)answers["worker"]!);
        Assert.Equal("undecided", (string?)answers["hosting"]);
        Assert.Equal("", (string?)answers["description"]);
        Assert.Null(answers["auth"]);   // required, no default: validation names it
    }

    [Fact]
    public void The_end_of_the_input_stops_with_the_missing_required_value()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Ask("{}", ""));

        Assert.Contains("name", error.Message, StringComparison.Ordinal);
    }
}
