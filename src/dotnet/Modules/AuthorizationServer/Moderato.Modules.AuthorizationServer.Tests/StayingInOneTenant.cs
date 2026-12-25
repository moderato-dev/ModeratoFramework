using System.Net;
using Moderato.AspNetCore.Bff;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class StayingInOneTenant(
    AuthorizationServerDatabase database
) : IClassFixture<AuthorizationServerDatabase>
{
    [Fact]
    public async Task A_call_to_another_tenant_is_refused()
    {
        await using var app = await StartWithTenantInPathAsync();
        var tokens = await ConnectInPathAsync(app);

        Assert.Equal(TestTenants.Acme, (await app.WhoAmIAsync(tokens, $"/t/acme{ConnectApp.Me}")).TenantId);
        Assert.Equal(HttpStatusCode.NotFound, await app.StatusOfCallAsync(tokens, $"/t/globex{ConnectApp.Me}"));
    }

    [Fact]
    public async Task A_call_that_names_no_tenant_is_in_the_tenant_of_the_token()
    {
        await using var app = await ConnectApp.StartAsync(database, tenants: tenants => tenants.UseSessionChoice());

        var tokens = await app.ConnectAsync("alice", TestTenants.Globex);

        Assert.Equal(TestTenants.Globex, (await app.WhoAmIAsync(tokens)).TenantId);
    }

    [Fact]
    public async Task Every_tenant_path_has_the_same_authorization_server()
    {
        await using var app = await StartWithTenantInPathAsync();

        using var refused = await app.Client.GetAsync(
            new Uri($"/t/acme{ConnectApp.Me}", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(
            "Bearer resource_metadata=\"https://app.test/.well-known/oauth-protected-resource/t/acme/api/me\"",
            refused.Headers.WwwAuthenticate.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(PromptValues.None)]
    public async Task A_user_who_is_signed_in_to_one_tenant_connects_there_without_signing_in_again(string? prompt)
    {
        await using var app = await StartWithTenantInPathAsync();
        using var browser = await app.SignInAsync("alice");

        using var inTenant = await browser.NavigateAsync(ConnectApp.AuthorizeUrl(("prompt", prompt)));

        Assert.Equal(HttpStatusCode.Redirect, inTenant.StatusCode);
        Assert.Equal(
            $"/t/acme{ConnectApp.AuthorizeUrl(("prompt", prompt))}",
            inTenant.Headers.Location!.OriginalString);
        using var response = await browser.NavigateAsync(inTenant.Headers.Location.OriginalString);
        var tokens = await app.TradeAsync(ConnectApp.AnswerIn(response)["code"]);
        Assert.Equal(TestTenants.Acme, (await app.WhoAmIAsync(tokens)).TenantId);
    }

    [Fact]
    public async Task A_user_who_is_signed_in_to_two_tenants_is_never_connected_to_one_of_them_unasked()
    {
        await using var app = await StartWithTenantInPathAsync();
        using var browser = await app.SignInAsync("alice");
        using var second = await app.App.SignInAsync(
            browser,
            new FakeOidcUser("alice", "alice") { Tenant = "globex", TenantId = Guid.Parse(TestTenants.Globex) },
            TestTenants.Globex);

        using var response = await browser.NavigateAsync(ConnectApp.AuthorizeUrl(("prompt", PromptValues.None)));

        Assert.Equal(Errors.LoginRequired, ConnectApp.AnswerIn(response)["error"]);
    }

    [Fact]
    public async Task A_user_in_no_tenant_must_choose_one_first()
    {
        await using var app = await ConnectApp.StartAsync(database);
        using var browser = await app.SignInAsync("operator", tenant: null);

        using var response = await browser.NavigateAsync(ConnectApp.AuthorizeUrl());

        var question = await ConnectApp.QuestionInAsync(browser, response);
        Assert.Equal("choose-tenant", question.GetProperty("step").GetString());
    }

    private Task<ConnectApp> StartWithTenantInPathAsync() =>
        ConnectApp.StartAsync(database, tenants: tenants => tenants.UsePath("/t/{tenant}"));

    private static async Task<Tokens> ConnectInPathAsync(ConnectApp app)
    {
        using var browser = await app.SignInAsync("alice");
        using var response = await browser.NavigateAsync($"/t/acme{ConnectApp.AuthorizeUrl()}");
        var answer = ConnectApp.AnswerIn(response);
        Assert.Equal("https://app.test/", answer["iss"]);
        return await app.TradeAsync(answer["code"]);
    }
}
