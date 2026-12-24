using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Time.Testing;

namespace Moderato.Testing.Integration.Tests;

public sealed class SigningInAtTheFakeOidcProvider : IDisposable
{
    private const string Verifier = "a-code-verifier-of-at-least-forty-three-characters-long";
    private const string RedirectUri = "https://app.test/bff/signin-oidc";

    private static readonly FakeOidcUser Bob = new("bob", "Bob Buyer")
    {
        Tenant = "globex",
        TenantId = Guid.Parse(TestTenants.Globex),
        Roles = ["viewer"],
        Email = "bob@globex.test"
    };

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));
    private readonly FakeOidcProvider _provider;

    public SigningInAtTheFakeOidcProvider() => _provider = Provider();

    public void Dispose() => _provider.Dispose();

    private FakeOidcProvider Provider(Action<FakeOidcProviderOptions>? configure = null)
    {
        var options = new FakeOidcProviderOptions
        {
            Issuer = new Uri("https://idp.test/realms/test"),
            ClientId = "app",
            ClientSecret = "secret"
        };
        options.RedirectUris.Add(RedirectUri);
        options.Users.Add(Bob);
        configure?.Invoke(options);
        return new FakeOidcProvider(options, _time);
    }

    private static Uri AuthorizeRequest(
        FakeOidcProvider provider,
        string? challengeMethod = "S256",
        string redirectUri = RedirectUri) =>
        new(QueryHelpers.AddQueryString(provider.AuthorizationEndpoint.ToString(), new Dictionary<string, string?>
        {
            ["client_id"] = "app",
            ["response_type"] = "code",
            ["redirect_uri"] = redirectUri,
            ["code_challenge"] = challengeMethod is null
                ? null
                : Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(Verifier))),
            ["code_challenge_method"] = challengeMethod,
            ["nonce"] = "n-1",
            ["state"] = "s-1",
        }.Where(pair => pair.Value is not null)));

    private static Dictionary<string, string> TokenRequest(
        string code,
        string secret = "secret",
        string verifier = Verifier) => new()
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = "app",
            ["client_secret"] = secret,
            ["code"] = code,
            ["redirect_uri"] = RedirectUri,
            ["code_verifier"] = verifier,
        };

    private static string Base64Url(byte[] bytes) => WebEncoders.Base64UrlEncode(bytes);

    private static JsonObject Payload(string jwt) =>
        JsonNode.Parse(WebEncoders.Base64UrlDecode(jwt.Split('.')[1]))!.AsObject();

    [Fact]
    public void Discovery_names_the_endpoints_under_the_issuer()
    {
        var discovery = _provider.Discovery();

        Assert.Equal("https://idp.test/realms/test", discovery["issuer"]!.GetValue<string>());
        Assert.Equal("https://idp.test/realms/test/authorize", discovery["authorization_endpoint"]!.GetValue<string>());
        Assert.Equal("https://idp.test/realms/test/token", discovery["token_endpoint"]!.GetValue<string>());
        Assert.Equal("https://idp.test/realms/test/jwks", discovery["jwks_uri"]!.GetValue<string>());
        Assert.Equal("https://idp.test/realms/test/logout", discovery["end_session_endpoint"]!.GetValue<string>());
        Assert.Equal("S256", discovery["code_challenge_methods_supported"]![0]!.GetValue<string>());
    }

    [Fact]
    public void The_code_flow_with_PKCE_returns_an_ID_token_signed_with_the_published_key()
    {
        var authorization = _provider.Authorize(AuthorizeRequest(_provider), "bob");
        Assert.Equal(new Uri(RedirectUri), authorization.RedirectUri);
        Assert.Equal("s-1", authorization.Fields["state"]);

        var response = _provider.Token(TokenRequest(authorization.Fields["code"]));

        Assert.Equal(HttpStatusCode.OK, response.Status);
        var idToken = response.Body["id_token"]!.GetValue<string>();
        var parts = idToken.Split('.');
        var key = _provider.Jwks()["keys"]![0]!;
        using var rsa = RSA.Create(new RSAParameters
        {
            Modulus = WebEncoders.Base64UrlDecode(key["n"]!.GetValue<string>()),
            Exponent = WebEncoders.Base64UrlDecode(key["e"]!.GetValue<string>()),
        });
        Assert.True(
            rsa.VerifyData(
                Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"),
                WebEncoders.Base64UrlDecode(parts[2]),
                HashAlgorithmName.SHA256,
                RSASignaturePadding.Pkcs1));
        var payload = Payload(idToken);
        Assert.Equal("https://idp.test/realms/test", payload["iss"]!.GetValue<string>());
        Assert.Equal("app", payload["aud"]!.GetValue<string>());
        Assert.Equal("bob", payload["sub"]!.GetValue<string>());
        Assert.Equal("Bob Buyer", payload["name"]!.GetValue<string>());
        Assert.Equal("bob@globex.test", payload["email"]!.GetValue<string>());
        Assert.Equal(TestTenants.Globex, payload["tenant_id"]!.GetValue<string>());
        Assert.Equal("viewer", payload["roles"]![0]!.GetValue<string>());
        Assert.Equal("n-1", payload["nonce"]!.GetValue<string>());
        Assert.Equal(_time.GetUtcNow().ToUnixTimeSeconds(), payload["iat"]!.GetValue<long>());
    }

    [Fact]
    public void Roles_go_into_a_nested_claim_when_the_role_claim_type_is_a_path()
    {
        using var provider = Provider(options => options.RoleClaimType = "realm_access.roles");
        var authorization = provider.Authorize(AuthorizeRequest(provider), "bob");

        var payload = Payload(
            provider.Token(TokenRequest(authorization.Fields["code"])).Body["id_token"]!.GetValue<string>());

        Assert.Equal("viewer", payload["realm_access"]!["roles"]![0]!.GetValue<string>());
    }

    [Fact]
    public void Extra_claims_of_a_user_reach_the_ID_token()
    {
        var user = Bob with { Claims = new JsonObject { ["groups"] = new JsonArray("g-1") } };
        var authorization = _provider.Authorize(AuthorizeRequest(_provider), user);

        var payload = Payload(
            _provider.Token(TokenRequest(authorization.Fields["code"])).Body["id_token"]!.GetValue<string>());

        Assert.Equal("g-1", payload["groups"]![0]!.GetValue<string>());
    }

    [Fact]
    public void A_wrong_code_verifier_is_an_invalid_grant()
    {
        var authorization = _provider.Authorize(AuthorizeRequest(_provider), "bob");

        var response = _provider.Token(
            TokenRequest(
                authorization.Fields["code"],
                verifier: "another-verifier-of-at-least-forty-three-characters"));

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Equal("invalid_grant", response.Body["error"]!.GetValue<string>());
    }

    [Fact]
    public void A_wrong_client_secret_is_an_invalid_client()
    {
        var authorization = _provider.Authorize(AuthorizeRequest(_provider), "bob");

        var response = _provider.Token(TokenRequest(authorization.Fields["code"], secret: "guess"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.Status);
        Assert.Equal("invalid_client", response.Body["error"]!.GetValue<string>());
    }

    [Fact]
    public void A_code_is_redeemed_once()
    {
        var authorization = _provider.Authorize(AuthorizeRequest(_provider), "bob");
        Assert.Equal(HttpStatusCode.OK, _provider.Token(TokenRequest(authorization.Fields["code"])).Status);

        var again = _provider.Token(TokenRequest(authorization.Fields["code"]));

        Assert.Equal("invalid_grant", again.Body["error"]!.GetValue<string>());
    }

    [Fact]
    public void An_authorization_request_without_PKCE_is_refused()
    {
        var error = Assert.Throws<FakeOidcException>(
            () => _provider.Authorize(AuthorizeRequest(_provider, challengeMethod: null), "bob"));

        Assert.Contains("S256", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://acme.localhost:7180/bff/signin-oidc", true)]
    [InlineData("https://localhost:7180/bff/signin-oidc", false)]
    [InlineData("https://.localhost:7180/bff/signin-oidc", false)]
    [InlineData("https://a.b.localhost:7180/bff/signin-oidc", false)]
    [InlineData("https://evil.test/x.localhost:7180/bff/signin-oidc", false)]
    public void A_wildcard_registers_one_subdomain_per_tenant(string callback, bool isAllowed)
    {
        using var provider = Provider(options => options.RedirectUris.Add("https://*.localhost:7180/bff/signin-oidc"));

        var error = Record.Exception(
            () => provider.Authorize(AuthorizeRequest(provider, redirectUri: callback), Bob));

        Assert.Equal(isAllowed, error is null);
    }

    [Fact]
    public void An_unregistered_redirect_URI_is_refused()
    {
        var error = Assert.Throws<FakeOidcException>(
            () => _provider.Authorize(AuthorizeRequest(_provider, redirectUri: "https://evil.test/cb"), "bob"));

        Assert.Contains("redirect_uri", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_user_is_refused()
    {
        var error = Assert.Throws<FakeOidcException>(() => _provider.Authorize(AuthorizeRequest(_provider), "mallory"));

        Assert.Contains("mallory", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Signing_out_returns_to_the_registered_post_logout_URI_with_the_state()
    {
        using var provider = Provider(
            options => options.PostLogoutRedirectUris.Add("https://app.test/bff/signout-callback-oidc"));

        var back = provider.EndSession(
            new Uri(
                provider.EndSessionEndpoint
                    + "?post_logout_redirect_uri=https%3A%2F%2Fapp.test%2Fbff%2Fsignout-callback-oidc&state=s-2"));

        Assert.Equal(new Uri("https://app.test/bff/signout-callback-oidc?state=s-2"), back);
    }

    [Fact]
    public void Signing_out_to_an_unregistered_URI_is_refused() =>
        Assert.Throws<FakeOidcException>(
            () => _provider.EndSession(
                new Uri(_provider.EndSessionEndpoint + "?post_logout_redirect_uri=https%3A%2F%2Fevil.test%2F")));
}
