using System.Text.Json.Nodes;

namespace Moderato.Cli.Tests;

public sealed class FillingTheChoicesTable
{
    // The generated CLAUDE.md: the template with the app name filled in, as dotnet new writes it.
    private static readonly string Template = Repo.Read("templates", "app", "CLAUDE.md").Replace(
        "ModeratoApp",
        "Ticketing",
        StringComparison.Ordinal);

    private static string Fill(string answers) =>
        ChoicesTable.Fill(
            Template,
            AppSchema.Load(),
            Answers.Resolve(AppSchema.Load(), JsonNode.Parse(answers)!.AsObject(), prompter: null));

    private static string Row(string text, string choice) =>
        text.Split('\n').Single(line => line.StartsWith($"|{choice}|", StringComparison.Ordinal));

    [Fact]
    public void The_answers_replace_the_placeholders_of_their_rows()
    {
        var text = Fill("""
            { "name": "Ticketing", "description": "Support tickets for the help desk.", "hosting": "container-apps", "worker": true,
              "auth": "oidc", "timeZone": "Europe/Amsterdam", "tickets": "jira", "ticketKey": "HELP" }
            """);

        Assert.Contains("\nSupport tickets for the help desk.\n", text, StringComparison.Ordinal);
        Assert.Equal(
            "|Hosting|Container Apps; background work in the worker host (`src/Ticketing.Worker`)|",
            Row(text, "Hosting"));
        Assert.Equal(
            "|Identity provider · sign-in|OpenID Connect (Entra ID, Entra External ID or Google) · BFF|",
            Row(text, "Identity provider · sign-in"));
        Assert.Equal("|Default time zone|Europe/Amsterdam|", Row(text, "Default time zone"));
        Assert.Equal("|Tickets|Jira, key HELP|", Row(text, "Tickets"));
    }

    [Fact]
    public void An_undecided_choice_keeps_its_placeholder_so_it_is_asked_later()
    {
        var text = Fill("""{ "name": "Ticketing" }""");

        Assert.Equal(
            "|Hosting|<App Service / Container Apps / Functions>; background work in the web host "
            + "(`Host:BackgroundWork`)|",
            Row(text, "Hosting"));
        Assert.Equal(Row(Template, "Identity provider · sign-in"), Row(text, "Identity provider · sign-in"));
        Assert.Equal(Row(Template, "Default time zone"), Row(text, "Default time zone"));
        Assert.Equal(Row(Template, "Tickets"), Row(text, "Tickets"));
        Assert.Contains("<What the app does, for whom.>", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("fake", "Fake OIDC (choose a provider before production) · BFF")]
    [InlineData("windows", "Windows (Negotiate: Kerberos/NTLM) · BFF")]
    [InlineData("none", "None: no user sign-in")]
    public void The_auth_answer_fills_the_identity_provider_row(string auth, string row)
    {
        Assert.Equal(
            $"|Identity provider · sign-in|{row}|",
            Row(Fill($$"""{ "name": "Ticketing", "auth": "{{auth}}" }"""), "Identity provider · sign-in"));
    }

    [Theory]
    [InlineData("oidc", "OpenID Connect (Entra ID, Entra External ID or Google) · bearer tokens")]
    [InlineData("windows", "Windows (Negotiate: Kerberos/NTLM) · BFF")]
    public void Bearer_tokens_fill_the_identity_provider_row_where_the_sign_in_allows_them(string auth, string row)
    {
        Assert.Equal(
            $"|Identity provider · sign-in|{row}|",
            Row(
                Fill($$"""{ "name": "Ticketing", "auth": "{{auth}}", "apiAuth": "bearer" }"""),
                "Identity provider · sign-in"));
    }

    [Fact]
    public void A_ticket_system_without_a_key_keeps_the_key_placeholder()
    {
        Assert.Equal(
            "|Tickets|Azure Boards, key <1234>|",
            Row(Fill("""{ "name": "Ticketing", "tickets": "azure-boards" }"""), "Tickets"));
    }

    [Fact]
    public void A_missing_row_fails_instead_of_skipping_the_answer()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            ChoicesTable.Fill(
                "# Ticketing\n",
                AppSchema.Load(),
                Answers.Resolve(AppSchema.Load(), new JsonObject { ["name"] = "Ticketing" }, prompter: null)));

        Assert.Contains("Hosting", error.Message, StringComparison.Ordinal);
    }
}
