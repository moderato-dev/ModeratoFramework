using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Moderato.AspNetCore.Bff.Tests;

/// <summary>A user as the identity provider knows them; <see cref="RealmRoles"/> land in <c>realm_access.roles</c> (Keycloak).</summary>
internal sealed record FakeUser(string Sub, string Name, string? Email = null, string? TenantId = null, params IReadOnlyList<string> RealmRoles)
{
    /// <summary>Roles as a top-level <c>roles</c> claim (Entra ID app roles).</summary>
    public IReadOnlyList<string> Roles { get; init; } = [];
}

/// <summary>The browser's form post from the identity provider back to the app (<c>response_mode=form_post</c>).</summary>
internal sealed record AuthorizationResponse(Uri RedirectUri, IReadOnlyDictionary<string, string> Fields);

/// <summary>
/// An OpenID Connect provider in the test: discovery, JWKS and token endpoints as the app's back channel, the authorize
/// endpoint as a method (the browser's part), RS256 ID tokens with a test key. The token endpoint checks the client secret,
/// the redirect URI and the PKCE verifier (S256), so a flow without PKCE fails.
/// </summary>
internal sealed class FakeIdentityProvider(TimeProvider time) : HttpMessageHandler
{
    public static readonly Uri Authority = new("https://idp.test/realms/test");
    public const string ClientId = "bff-client";
    public const string ClientSecret = "bff-secret";

    private const string AuthorizePath = "/realms/test/protocol/openid-connect/auth";
    private const string TokenPath = "/realms/test/protocol/openid-connect/token";
    private const string JwksPath = "/realms/test/protocol/openid-connect/certs";
    private const string EndSessionPath = "/realms/test/protocol/openid-connect/logout";

    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "test-key" };
    private readonly ConcurrentDictionary<string, PendingCode> _codes = new(StringComparer.Ordinal);

    public static Uri AuthorizeEndpoint { get; } = new(Authority, AuthorizePath);

    public static Uri EndSessionEndpoint { get; } = new(Authority, EndSessionPath);

    /// <summary>The form fields of the last token request.</summary>
    public IReadOnlyDictionary<string, string> LastTokenRequest { get; private set; } = new Dictionary<string, string>();

    /// <summary>The user signs in at the authorize endpoint: checks the request and answers with a code for the app's callback.</summary>
    public AuthorizationResponse Authorize(Uri authorizeRequest, FakeUser user)
    {
        Assert.Equal(AuthorizeEndpoint.GetLeftPart(UriPartial.Path), authorizeRequest.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(authorizeRequest.Query);
        Assert.Equal(ClientId, query["client_id"].ToString());
        Assert.Equal("code", query["response_type"].ToString());
        Assert.Equal("S256", query["code_challenge_method"].ToString());

        var code = Guid.NewGuid().ToString("N");
        _codes[code] = new PendingCode(user, query["redirect_uri"].ToString(), query["code_challenge"].ToString(), query["nonce"].ToString());
        return new AuthorizationResponse(new Uri(query["redirect_uri"].ToString()), new Dictionary<string, string>
        {
            ["code"] = code,
            ["state"] = query["state"].ToString(),
        });
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal)) return Json(Discovery());
        if (path == JwksPath) return Json(Jwks());
        if (path == TokenPath && request.Content is not null)
            return Token(QueryHelpers.ParseQuery(await request.Content.ReadAsStringAsync(cancellationToken))
                .ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal));
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _key.Rsa.Dispose();
        base.Dispose(disposing);
    }

    private static JsonObject Discovery() => new()
    {
        ["issuer"] = Authority.ToString(),
        ["authorization_endpoint"] = AuthorizeEndpoint.ToString(),
        ["token_endpoint"] = new Uri(Authority, TokenPath).ToString(),
        ["jwks_uri"] = new Uri(Authority, JwksPath).ToString(),
        ["end_session_endpoint"] = EndSessionEndpoint.ToString(),
        ["response_types_supported"] = new JsonArray("code"),
        ["subject_types_supported"] = new JsonArray("public"),
        ["id_token_signing_alg_values_supported"] = new JsonArray("RS256"),
        ["code_challenge_methods_supported"] = new JsonArray("S256"),
    };

    private JsonObject Jwks()
    {
        var key = JsonWebKeyConverter.ConvertFromRSASecurityKey(new RsaSecurityKey(_key.Rsa.ExportParameters(includePrivateParameters: false)) { KeyId = _key.KeyId });
        return new JsonObject
        {
            ["keys"] = new JsonArray(new JsonObject { ["kty"] = "RSA", ["use"] = "sig", ["alg"] = "RS256", ["kid"] = key.Kid, ["n"] = key.N, ["e"] = key.E }),
        };
    }

    private HttpResponseMessage Token(Dictionary<string, string> form)
    {
        LastTokenRequest = form;
        if (form.GetValueOrDefault("grant_type") != "authorization_code"
            || form.GetValueOrDefault("client_id") != ClientId
            || form.GetValueOrDefault("client_secret") != ClientSecret
            || !_codes.TryRemove(form.GetValueOrDefault("code") ?? "", out var pending)
            || form.GetValueOrDefault("redirect_uri") != pending.RedirectUri
            || Challenge(form.GetValueOrDefault("code_verifier") ?? "") != pending.CodeChallenge)
            return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("""{"error":"invalid_grant"}""", Encoding.UTF8, "application/json") };

        return Json(new JsonObject
        {
            ["access_token"] = "opaque-access-token",
            ["token_type"] = "Bearer",
            ["expires_in"] = 300,
            ["id_token"] = IdToken(pending.User, pending.Nonce),
        });
    }

    private string IdToken(FakeUser user, string nonce)
    {
        var now = time.GetUtcNow().ToUnixTimeSeconds();
        var payload = new JsonObject
        {
            ["iss"] = Authority.ToString(),
            ["aud"] = ClientId,
            ["sub"] = user.Sub,
            ["name"] = user.Name,
            ["preferred_username"] = user.Sub,
            ["nonce"] = nonce,
            ["sid"] = "idp-session-1",
            ["iat"] = now,
            ["nbf"] = now,
            ["exp"] = now + 300,
            ["realm_access"] = new JsonObject { ["roles"] = new JsonArray([.. user.RealmRoles.Select(role => JsonValue.Create(role))]) },
        };
        if (user.Email is not null) payload["email"] = user.Email;
        if (user.TenantId is not null) payload["tenant_id"] = user.TenantId;
        if (user.Roles.Count > 0) payload["roles"] = new JsonArray([.. user.Roles.Select(role => JsonValue.Create(role))]);
        return new JsonWebTokenHandler().CreateToken(payload.ToJsonString(), new SigningCredentials(_key, SecurityAlgorithms.RsaSha256));
    }

    private static string Challenge(string verifier) =>
        Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    private static HttpResponseMessage Json(JsonNode body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body.ToJsonString(JsonSerializerOptions.Web), Encoding.UTF8, "application/json") };

    private sealed record PendingCode(FakeUser User, string RedirectUri, string CodeChallenge, string Nonce);
}
