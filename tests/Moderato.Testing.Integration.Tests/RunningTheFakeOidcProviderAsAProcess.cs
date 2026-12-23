using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;

namespace Moderato.Testing.Integration.Tests;

public sealed partial class RunningTheFakeOidcProviderAsAProcess : IDisposable
{
    private const string Verifier = "a-code-verifier-of-at-least-forty-three-characters-long";
    private const string RedirectUri = "https://localhost:7180/bff/signin-oidc";

    private readonly string _personas = Path.Combine(Path.GetTempPath(), $"personas-{Guid.NewGuid():N}.json");

    public RunningTheFakeOidcProviderAsAProcess() => File.WriteAllText(_personas, $$"""
        [
          { "id": "alice", "name": "Alice Admin", "tenant": "acme", "tenantId": "{{TestTenants.Acme}}", "roles": ["admin"] },
          { "id": "bob", "name": "Bob Buyer", "tenant": "globex", "tenantId": "{{TestTenants.Globex}}",
            "roles": ["viewer"], "email": "bob@globex.test" }
        ]
        """);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => File.Delete(_personas);

    private async Task<WebApplication> StartAsync(string environment = "Development", string? personas = null)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["FakeOidc:Issuer"] = "http://localhost:5290",
            ["FakeOidc:ClientId"] = "app",
            ["FakeOidc:ClientSecret"] = "secret",
            ["FakeOidc:PersonasPath"] = personas ?? _personas,
            ["FakeOidc:RedirectUris:0"] = RedirectUri,
            ["FakeOidc:PostLogoutRedirectUris:0"] = "https://localhost:7180/bff/signout-callback-oidc",
        });
        builder.AddFakeOidcProvider();
        var app = builder.Build();
        app.MapFakeOidcProvider();
        await app.StartAsync(Cancellation);
        return app;
    }

    private static string AuthorizeQuery() => QueryString(new Dictionary<string, string?>
    {
        ["client_id"] = "app",
        ["response_type"] = "code",
        ["response_mode"] = "form_post",
        ["redirect_uri"] = RedirectUri,
        ["code_challenge"] = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(Verifier))),
        ["code_challenge_method"] = "S256",
        ["nonce"] = "n-1",
        ["state"] = "s-1",
    });

    private static string QueryString(Dictionary<string, string?> values) => QueryHelpers.AddQueryString("", values);

    [Fact]
    public async Task The_sign_in_page_offers_every_persona_of_the_file()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        var page = await client.GetStringAsync(
            new Uri("/authorize" + AuthorizeQuery(), UriKind.Relative),
            Cancellation);

        Assert.Contains("data-testid=\"sign-in-alice\"", page, StringComparison.Ordinal);
        Assert.Contains("data-testid=\"sign-in-bob\"", page, StringComparison.Ordinal);
        Assert.Contains("Bob Buyer", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Choosing_a_persona_posts_the_code_to_the_app_and_the_app_redeems_it_over_the_back_channel()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();
        var fields = QueryHelpers.ParseQuery(AuthorizeQuery()).ToDictionary(
            pair => pair.Key,
            pair => pair.Value.ToString());
        fields["user"] = "bob";

        using var chosen = await client.PostAsync(
            new Uri("/authorize", UriKind.Relative),
            new FormUrlEncodedContent(fields),
            Cancellation);
        var form = await chosen.Content.ReadAsStringAsync(Cancellation);

        Assert.Equal(HttpStatusCode.OK, chosen.StatusCode);
        Assert.Contains($"action=\"{RedirectUri}\"", form, StringComparison.Ordinal);
        Assert.Contains("name=\"state\" value=\"s-1\"", form, StringComparison.Ordinal);
        var code = CodeField().Match(form).Groups[1].Value;
        var discovery = JsonNode.Parse(
            await client.GetStringAsync(new Uri("/.well-known/openid-configuration", UriKind.Relative), Cancellation))!;
        Assert.Equal("http://localhost:5290/token", discovery["token_endpoint"]!.GetValue<string>());
        using var token = await client.PostAsync(new Uri(
            "/token",
            UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["client_id"] = "app",
                ["client_secret"] = "secret",
                ["code"] = code,
                ["redirect_uri"] = RedirectUri,
                ["code_verifier"] = Verifier,
            }), Cancellation);
        Assert.Equal(HttpStatusCode.OK, token.StatusCode);
        var jwks = JsonNode.Parse(await client.GetStringAsync(new Uri("/jwks", UriKind.Relative), Cancellation))!;
        Assert.Equal("RSA", jwks["keys"]![0]!["kty"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_refused_request_answers_400_with_the_reason()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            new Uri(
                "/authorize?client_id=app&response_type=code&redirect_uri=https%3A%2F%2Fevil.test%2F",
                UriKind.Relative),
            Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            "redirect_uri",
            await response.Content.ReadAsStringAsync(Cancellation),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Signing_out_redirects_back_to_the_app()
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync(
            new Uri(
                "/logout?post_logout_redirect_uri=https%3A%2F%2Flocalhost%3A7180%2Fbff%2Fsignout-callback-oidc&"
                + "state=s-2",
                UriKind.Relative),
            Cancellation);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(new Uri("https://localhost:7180/bff/signout-callback-oidc?state=s-2"), response.Headers.Location);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Refuses_to_start_outside_Development_and_Testing(string environment)
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(environment));

        Assert.Contains(environment, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_persona_with_a_tenant_but_no_tenant_id_stops_the_start_with_the_persona_named()
    {
        var textOnly = Path.Combine(Path.GetTempPath(), $"personas-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(
            textOnly,
            """[{ "id": "alice", "name": "Alice", "tenant": "acme" }]""",
            Cancellation);
        try
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(personas: textOnly));

            Assert.StartsWith(
                $"Persona 'alice' in {textOnly} has tenant 'acme' without its tenantId",
                error.Message,
                StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(textOnly);
        }
    }

    [Fact]
    public async Task A_persona_without_an_id_fails_the_start_naming_the_file()
    {
        var broken = Path.Combine(Path.GetTempPath(), $"personas-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(broken, """[{ "name": "Nobody" }]""", Cancellation);
        try
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(personas: broken));

            Assert.Contains(broken, error.Message, StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(broken);
        }
    }

    [GeneratedRegex("name=\"code\" value=\"([^\"]+)\"")]
    private static partial Regex CodeField();
}
