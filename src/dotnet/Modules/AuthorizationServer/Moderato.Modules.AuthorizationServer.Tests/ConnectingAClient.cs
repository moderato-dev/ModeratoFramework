using Moderato.Modules.AuthorizationServer.Infrastructure.Database;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.Testing.Integration.EntityFrameworkCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ConnectingAClient(
    ConnectAppFixture fixture
) : IClassFixture<ConnectAppFixture>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_client_calls_the_app_as_the_user_who_connected_it()
    {
        var app = fixture.App;

        var me = await app.WhoAmIAsync(await app.ConnectAsync("alice"));

        Assert.Equal(TestTenants.Acme, me.TenantId);
        Assert.Equal("alice", (await app.App.Users.FindByIdAsync(
            AspNetCore.Identity.AppUserId.Parse(me.UserId!, null),
            Cancel))!.DisplayName);
    }

    [Fact]
    public async Task An_app_without_tenants_connects_a_client_too()
    {
        await using var app = await ConnectApp.StartAsync(fixture, isMultiTenant: false);

        Assert.Null((await app.WhoAmIAsync(await app.ConnectAsync("alice", tenant: null))).TenantId);
    }

    [Fact]
    public async Task A_refresh_token_gives_new_tokens()
    {
        var app = fixture.App;
        var first = await app.ConnectAsync("alice");

        app.App.Time.Advance(TimeSpan.FromHours(2));
        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(first));
        using var refreshed = await app.RefreshAsync(first);

        Assert.Equal(HttpStatusCode.OK, await app.StatusOfCallAsync(await ConnectApp.TokensInAsync(refreshed)));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("a-code-verifier-of-at-least-forty-three-characters", "plain")]
    public async Task A_client_without_PKCE_is_refused(string? challenge, string? method)
    {
        var app = fixture.App;
        using var browser = await app.SignInAsync("alice");

        using var response = await browser.NavigateAsync(
            ConnectApp.AuthorizeUrl(("code_challenge", challenge), ("code_challenge_method", method)));

        Assert.Equal(Errors.InvalidRequest, ConnectApp.AnswerIn(response)["error"]);
    }

    [Theory]
    [InlineData("client_id", "somebody-else")]
    [InlineData("client_id", null)]
    [InlineData("redirect_uri", "https://other.test/callback")]
    public async Task A_client_or_address_the_app_does_not_know_gets_no_answer_the_user_does(string name, string? value)
    {
        using var browser = await fixture.App.SignInAsync("alice");

        using var response = await browser.NavigateAsync(ConnectApp.AuthorizeUrl((name, value)));

        Assert.Equal(Errors.InvalidRequest, ConnectApp.ShownErrorIn(response));
    }

    [Fact]
    public async Task The_client_gets_its_state_back_with_an_error_also_before_anyone_signed_in()
    {
        using var browser = fixture.App.App.CreateBrowser();

        using var response = await browser.NavigateAsync(
            ConnectApp.AuthorizeUrl(("scope", "unknown"), ("state", "s-1")));

        var answer = ConnectApp.AnswerIn(response);
        Assert.Equal((Errors.InvalidScope, "s-1"), (answer["error"], answer["state"]));
    }

    [Theory]
    [InlineData("response_type", null, Errors.InvalidRequest)]
    [InlineData("response_type", "nonsense", Errors.UnsupportedResponseType)]
    [InlineData("response_mode", "nonsense", Errors.InvalidRequest)]
    [InlineData("response_mode", "form_post", Errors.InvalidRequest)]
    public async Task A_client_hears_that_its_way_to_get_the_answer_is_wrong(string name, string? value, string error)
    {
        using var browser = await fixture.App.SignInAsync("alice");

        using var response = await browser.NavigateAsync(ConnectApp.AuthorizeUrl((name, value), ("state", "s-1")));

        var answer = ConnectApp.AnswerIn(response);
        Assert.Equal((error, "s-1"), (answer["error"], answer["state"]));
    }

    [Fact]
    public async Task A_client_that_names_no_address_hears_of_an_error_at_its_only_one()
    {
        using var browser = await fixture.App.SignInAsync("alice");

        using var works = await browser.NavigateAsync(ConnectApp.AuthorizeUrl(("redirect_uri", null)));
        using var wrong = await browser.NavigateAsync(
            ConnectApp.AuthorizeUrl(("redirect_uri", null), ("scope", "unknown")));

        Assert.Contains("code", ConnectApp.AnswerIn(works));
        Assert.Equal(Errors.InvalidScope, ConnectApp.AnswerIn(wrong)["error"]);
    }

    [Fact]
    public async Task A_user_who_is_not_signed_in_signs_in_first_and_comes_back()
    {
        var app = fixture.App;
        using var browser = app.App.CreateBrowser();

        using var response = await browser.NavigateAsync(ConnectApp.AuthorizeUrl());

        Assert.Equal(
            $"{BffDefaults.LoginPath}?returnUrl={Uri.EscapeDataString(ConnectApp.AuthorizeUrl())}",
            response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task A_browser_that_comes_from_another_site_loads_the_page_again_to_send_its_session()
    {
        var app = fixture.App;
        using var request = new HttpRequestMessage(HttpMethod.Get, ConnectApp.AuthorizeUrl());
        request.Headers.Add("Sec-Fetch-Site", "cross-site");

        using var response = await app.Client.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(
            $"content=\"0;url={System.Text.Encodings.Web.HtmlEncoder.Default.Encode(ConnectApp.AuthorizeUrl())}\"",
            await response.Content.ReadAsStringAsync(Cancel),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_client_that_wants_no_page_hears_that_the_user_is_not_signed_in()
    {
        var app = fixture.App;
        using var browser = app.App.CreateBrowser();

        using var response = await browser.NavigateAsync(ConnectApp.AuthorizeUrl(("prompt", "none")));

        Assert.Equal(Errors.LoginRequired, ConnectApp.AnswerIn(response)["error"]);
    }

    [Fact]
    public async Task A_token_is_for_this_app_or_a_part_of_it_only()
    {
        var app = fixture.App;
        using var browser = await app.SignInAsync("alice");

        using var part = await browser.NavigateAsync(ConnectApp.AuthorizeUrl(("resource", "https://app.test/mcp")));
        using var other = await browser.NavigateAsync(ConnectApp.AuthorizeUrl(("resource", "https://other.test/mcp")));

        Assert.Contains("code", ConnectApp.AnswerIn(part));
        Assert.Equal(Errors.InvalidTarget, ConnectApp.AnswerIn(other)["error"]);
    }

    [Fact]
    public async Task The_metadata_tells_a_client_where_to_go_without_an_account()
    {
        var app = fixture.App;

        using var refused = await app.Client.GetAsync(new Uri(ConnectApp.Me, UriKind.Relative), Cancel);
        var resource = await app.Client.GetFromJsonAsync<JsonElement>(
            "/.well-known/oauth-protected-resource/api/me",
            Cancel);
        var server = await app.Client.GetFromJsonAsync<JsonElement>(
            "/.well-known/oauth-authorization-server",
            Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Equal(
            "Bearer resource_metadata=\"https://app.test/.well-known/oauth-protected-resource/api/me\"",
            refused.Headers.WwwAuthenticate.ToString());
        Assert.Equal("https://app.test/api/me", resource.GetProperty("resource").GetString());
        Assert.Equal("https://app.test/", resource.GetProperty("authorization_servers")[0].GetString());
        Assert.Equal("https://app.test/", server.GetProperty("issuer").GetString());
        Assert.Equal("https://app.test/connect/authorize", server.GetProperty("authorization_endpoint").GetString());
        Assert.Equal("https://app.test/connect/token", server.GetProperty("token_endpoint").GetString());
        Assert.Equal("S256", server.GetProperty("code_challenge_methods_supported")[0].GetString());
        Assert.Equal(
            ["fragment", "query"],
            server.GetProperty("response_modes_supported").EnumerateArray().Select(mode => mode.GetString()).Order());
    }

    [Fact]
    public async Task An_endpoint_takes_a_session_or_an_access_token_never_the_other()
    {
        var app = fixture.App;
        using var browser = await app.SignInAsync("alice");
        var tokens = await app.ConnectAsync("alice");

        using var sessionOnTokenEndpoint = await browser.FetchAsync(ConnectApp.Me);
        using var sessionOnOwnEndpoint = await browser.FetchAsync("/me");

        Assert.Equal(HttpStatusCode.Unauthorized, sessionOnTokenEndpoint.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sessionOnOwnEndpoint.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await app.StatusOfCallAsync(tokens, "/me"));
    }

    [Fact]
    public async Task The_migrated_schema_matches_the_model()
    {
        var app = fixture.App;

        await SchemaAssert.MatchesModelAsync<AuthorizationServerDbContext>(app.App.Services);
    }

    [Fact]
    public async Task Ended_tokens_are_deleted_after_a_while_and_working_ones_stay()
    {
        await using var app = await ConnectApp.StartAsync(fixture);
        var tokens = await app.ConnectAsync("alice");
        using var refreshed = await app.RefreshAsync(tokens);
        var current = await ConnectApp.TokensInAsync(refreshed);
        var cleanup = app.App.Services.GetRequiredService<TokenCleanup>();

        app.App.Time.Advance(TokenCleanup.KeptFor + TimeSpan.FromDays(1));
        await cleanup.RunAsync(Cancel);

        using var again = await app.RefreshAsync(current);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        // Unknown, no longer "already used": the row is gone, so using it again ends nothing.
        using var old = await app.RefreshAsync(tokens);
        Assert.Equal(HttpStatusCode.BadRequest, old.StatusCode);
        using var still = await app.RefreshAsync(await ConnectApp.TokensInAsync(again));
        Assert.Equal(HttpStatusCode.OK, still.StatusCode);
    }
}
