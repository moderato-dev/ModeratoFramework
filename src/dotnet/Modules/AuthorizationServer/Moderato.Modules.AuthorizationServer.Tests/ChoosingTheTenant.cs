using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Moderato.AspNetCore.Identity;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer.Tests;

// The app has the tenant in its path; the client only knows the address without one.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChoosingTheTenant(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    private const string Step = "choose-tenant";

    [Fact]
    public async Task A_user_who_is_signed_in_to_two_tenants_connects_the_chosen_one()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("alice");
        using var second = await app.App.SignInAsync(
            browser,
            new FakeOidcUser("alice", "alice") { Tenant = "globex", TenantId = Guid.Parse(TestTenants.Globex) },
            TestTenants.Globex);
        using var response = await browser.NavigateAsync(ConnectApp.AuthorizeUrl(("client_id", "stranger")));

        var question = await ConnectApp.QuestionInAsync(browser, response);
        var consent = await ChooseAsync(browser, response, TestTenants.Globex);
        var asked = (await ConnectApp.QuestionInAsync(browser, consent)).GetProperty("data");
        using var allowed = await ConnectApp.AnswerAsync(browser, consent, new { groups = Array.Empty<string>() });
        var tokens = await app.TradeAsync(ConnectApp.AnswerIn(allowed)["code"], "stranger");

        Assert.Equal(Step, question.GetProperty("step").GetString());
        Assert.Equal(["Acme", "Globex"], TenantsIn(question));
        Assert.Equal("Globex", asked.GetProperty("tenant").GetString());
        Assert.Equal(TestTenants.Globex, (await app.WhoAmIAsync(tokens)).TenantId);
        consent.Dispose();
    }

    [Fact]
    public async Task A_user_who_is_signed_in_to_one_tenant_is_asked_for_consent_there()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("alice");

        using var inTenant = await browser.NavigateAsync(ConnectApp.AuthorizeUrl(("client_id", "stranger")));
        using var response = await browser.NavigateAsync(inTenant.Headers.Location!.OriginalString);
        var question = await ConnectApp.QuestionInAsync(browser, response);

        Assert.Equal("consent", question.GetProperty("step").GetString());
        Assert.Equal("Acme", question.GetProperty("data").GetProperty("tenant").GetString());
    }

    [Fact]
    public async Task A_user_of_one_tenant_only_names_it_before_signing_in()
    {
        await using var app = await StartAsync(new UsersPerTenant());
        using var browser = app.App.CreateBrowser();
        using var response = await browser.NavigateAsync(ConnectApp.AuthorizeUrl());

        var question = await ConnectApp.QuestionInAsync(browser, response);
        using var unknown = await ConnectApp.CompleteAsync(browser, response, Step, new { tenant = "initech" });
        using var known = await ConnectApp.CompleteAsync(browser, response, Step, new { tenant = " ACME " });

        Assert.Empty(TenantsIn(question));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(
            AuthorizationServerProblemCodes.TenantNotFound,
            (await unknown.JsonAsync()).GetProperty("code").GetString());
        var url = (await known.JsonAsync()).GetProperty("url").GetString()!;
        Assert.StartsWith("/t/acme/bff/login?", url, StringComparison.Ordinal);
        Assert.Equal(
            ConnectApp.AuthorizeUrl(),
            QueryHelpers.ParseQuery(new Uri(Browser.Origin, url).Query)["returnUrl"].ToString());
    }

    [Fact]
    public async Task The_user_can_go_from_the_consent_to_another_tenant()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("alice");
        using var response = await browser.NavigateAsync(
            $"/t/acme{ConnectApp.AuthorizeUrl(("client_id", "stranger"))}");

        using var other = await ConnectApp.CompleteAsync(browser, response, "consent", new { isOtherTenant = true });

        Assert.Equal(Step, (await other.JsonAsync()).GetProperty("step").GetString());
        using var chosen = await ConnectApp.CompleteAsync(browser, response, Step, new { tenant = "globex" });
        Assert.StartsWith(
            "/t/globex/bff/login?",
            (await chosen.JsonAsync()).GetProperty("url").GetString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_client_that_wants_no_page_hears_that_the_user_must_choose()
    {
        await using var app = await StartAsync();
        using var browser = await app.SignInAsync("operator", tenant: null);

        using var response = await browser.NavigateAsync(ConnectApp.AuthorizeUrl(("prompt", "none")));

        Assert.Equal(Errors.InteractionRequired, ConnectApp.AnswerIn(response)["error"]);
    }

    private static IEnumerable<string?> TenantsIn(JsonElement question) =>
        question.GetProperty("data").GetProperty("tenants").EnumerateArray().Select(
            tenant => tenant.GetProperty("name").GetString());

    // Chooses, and follows the sign-in that is not needed any more to the consent.
    private static async Task<HttpResponseMessage> ChooseAsync(
        Browser browser,
        HttpResponseMessage response,
        string tenant)
    {
        using var chosen = await ConnectApp.CompleteAsync(browser, response, Step, new { tenant });
        using var login = await browser.NavigateAsync((await chosen.JsonAsync()).GetProperty("url").GetString()!);
        return await browser.NavigateAsync(login.Headers.Location!.OriginalString);
    }

    private async Task<ConnectApp> StartAsync(IAppUserStore? users = null)
    {
        var app = await ConnectApp.StartAsync(
            database,
            users: users,
            tenants: tenants => tenants.UsePath("/t/{tenant}"));
        await app.RegisterAsync(ConnectApp.Desktop with { ClientId = "stranger", IsTrusted = false });
        return app;
    }
}
