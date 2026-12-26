using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;

namespace Moderato.Testing.Integration;

/// <summary>A fake OpenID Connect provider for tests and local runs (ADR-0036): discovery, JWKS, the code flow with
/// PKCE and sign-out, in-process or as a process (<see cref="FakeOidcHostingExtensions"/>). Never in production: anyone
/// may pick any user.</summary>
public sealed class FakeOidcProvider : IDisposable
{
    private static readonly HashSet<string> IssuedClaims = new(StringComparer.Ordinal)
    {
        "iss", "aud", "sub", "name", "preferred_username", "nonce", "sid", "iat", "nbf", "exp", "email",
        "email_verified",
    };

    private readonly FakeOidcProviderOptions _options;
    private readonly TimeProvider _time;
    private readonly string _issuer;
    private readonly RSA _key = RSA.Create(2048);
    private readonly string _keyId = Guid.NewGuid().ToString("N");
    private readonly ConcurrentDictionary<string, PendingCode> _codes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Grant> _grants = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, FakeOidcUser?> _changedUsers = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<Grant> _sessions = [];

    /// <summary>Creates the provider; reads <see cref="FakeOidcProviderOptions.PersonasPath"/> when set.</summary>
    /// <param name="options">Issuer, client, users.</param>
    /// <param name="time">The clock of <c>iat</c>/<c>exp</c>; default the system clock.</param>
    public FakeOidcProvider(FakeOidcProviderOptions options, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.ClientId))
            throw new InvalidOperationException($"{FakeOidcProviderOptions.SectionName}:ClientId is required.");

        _options = options;
        // Run as a process, the provider issues tokens on the real clock; tests pass their fake one.
#pragma warning disable MOD0302
        _time = time ?? TimeProvider.System;
#pragma warning restore MOD0302
        _issuer = options.Issuer.ToString().TrimEnd('/');
        Users = [.. options.Users, .. options.PersonasPath is { Length: > 0 } path ? ReadPersonas(path) : []];
        AuthorizationEndpoint = new Uri(_issuer + "/authorize");
        TokenEndpoint = new Uri(_issuer + "/token");
        JwksUri = new Uri(_issuer + "/jwks");
        EndSessionEndpoint = new Uri(_issuer + "/logout");
    }

    /// <summary>The issuer as the ID token carries it (no trailing slash).</summary>
    public string Issuer => _issuer;

    /// <summary>The authorize endpoint (the browser's part).</summary>
    public Uri AuthorizationEndpoint { get; }

    /// <summary>The token endpoint (the app's back channel).</summary>
    public Uri TokenEndpoint { get; }

    /// <summary>The signing keys.</summary>
    public Uri JwksUri { get; }

    /// <summary>The end-session endpoint.</summary>
    public Uri EndSessionEndpoint { get; }

    /// <summary>
    /// The users the sign-in page offers: <see cref="FakeOidcProviderOptions.Users"/> and the personas file.
    /// </summary>
    public IReadOnlyList<FakeOidcUser> Users { get; }

    /// <summary>The form fields of the last token request.</summary>
    public IReadOnlyDictionary<string, string> LastTokenRequest { get; private set; } =
        new Dictionary<string, string>();

    /// <summary>Reads a <c>personas.json</c>: a JSON array of <c>{ "id", "name", "tenant", "tenantId",
    /// "roles": [], "email" }</c>.</summary>
    /// <returns>The users.</returns>
    /// <exception cref="InvalidOperationException">The file is missing, not such an array, or a persona has no id or
    /// name, or a tenant without its tenantId.</exception>
    public static IReadOnlyList<FakeOidcUser> ReadPersonas(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        try
        {
            var personas =
                JsonSerializer.Deserialize<List<Persona>>(File.ReadAllText(path), JsonSerializerOptions.Web) ?? [];
            if (personas.Find(persona => persona is { Tenant.Length: > 0, TenantId: null }) is { } textOnly)
            {
                throw new InvalidOperationException(
                    $"Persona '{textOnly.Id}' in {path} has tenant '{textOnly.Tenant}' without its tenantId (the GUID "
                    + "of Moderato:MultiTenancy:Tenants).");
            }

            return [.. personas.Select(persona => persona is { Id: { Length: > 0 } id, Name: { Length: > 0 } name }
                ? new FakeOidcUser(id, name) {
                    Tenant = persona.Tenant,
                    TenantId = persona.TenantId,
                    Roles = persona.Roles ?? [],
                    Email = persona.Email,
                    Claims = persona.Claims
                }
                : throw new InvalidOperationException($"Every persona in {path} needs an id and a name."))];
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                $"The personas file {path} cannot be read: {exception.Message}",
                exception);
        }
    }

    /// <summary>The discovery document (<c>/.well-known/openid-configuration</c>).</summary>
    /// <returns>The document.</returns>
    public JsonObject Discovery() => new()
    {
        ["issuer"] = _issuer,
        ["authorization_endpoint"] = AuthorizationEndpoint.ToString(),
        ["token_endpoint"] = TokenEndpoint.ToString(),
        ["jwks_uri"] = JwksUri.ToString(),
        ["end_session_endpoint"] = EndSessionEndpoint.ToString(),
        ["response_types_supported"] = new JsonArray("code"),
        ["response_modes_supported"] = new JsonArray("form_post", "query"),
        ["grant_types_supported"] = new JsonArray("authorization_code", "refresh_token"),
        ["subject_types_supported"] = new JsonArray("public"),
        ["id_token_signing_alg_values_supported"] = new JsonArray("RS256"),
        ["code_challenge_methods_supported"] = new JsonArray("S256"),
        ["token_endpoint_auth_methods_supported"] = new JsonArray("client_secret_post"),
        ["scopes_supported"] = new JsonArray("openid", "profile", "email", "offline_access"),
        ["backchannel_logout_supported"] = true,
        ["backchannel_logout_session_supported"] = true,
        ["frontchannel_logout_supported"] = true,
        ["frontchannel_logout_session_supported"] = true,
    };

    /// <summary>The public signing key (<c>jwks_uri</c>).</summary>
    /// <returns>The key set.</returns>
    public JsonObject Jwks()
    {
        var key = _key.ExportParameters(includePrivateParameters: false);
        return new JsonObject
        {
            ["keys"] = new JsonArray(new JsonObject
            {
                ["kty"] = "RSA",
                ["use"] = "sig",
                ["alg"] = "RS256",
                ["kid"] = _keyId,
                ["n"] = WebEncoders.Base64UrlEncode(key.Modulus!),
                ["e"] = WebEncoders.Base64UrlEncode(key.Exponent!),
            }),
        };
    }

    /// <summary>A user of <see cref="Users"/> signs in at the authorize endpoint.</summary>
    /// <param name="authorizationRequest">The authorize URL the app redirected the browser to.</param>
    /// <param name="userId">The user's id.</param>
    /// <returns>The code for the app's callback.</returns>
    /// <exception cref="FakeOidcException">An unknown user or an invalid request.</exception>
    public FakeOidcAuthorization Authorize(Uri authorizationRequest, string userId)
    {
        ArgumentNullException.ThrowIfNull(authorizationRequest);
        return Authorize(authorizationRequest, Users.FirstOrDefault(user => user.Id == userId)
            ?? throw new FakeOidcException(
                $"Unknown user '{userId}'. Known: {string.Join(", ", Users.Select(user => user.Id))}."));
    }

    /// <summary>Any user signs in at the authorize endpoint (tests make their own users).</summary>
    /// <param name="authorizationRequest">The authorize URL the app redirected the browser to.</param>
    /// <param name="user">The user.</param>
    /// <returns>The code for the app's callback.</returns>
    /// <exception cref="FakeOidcException">An invalid request.</exception>
    public FakeOidcAuthorization Authorize(Uri authorizationRequest, FakeOidcUser user)
    {
        ArgumentNullException.ThrowIfNull(authorizationRequest);
        ArgumentNullException.ThrowIfNull(user);
        if (!string.Equals(
            authorizationRequest.GetLeftPart(UriPartial.Path),
            AuthorizationEndpoint.ToString(),
            StringComparison.Ordinal))
            throw new FakeOidcException(
                $"Not the authorize endpoint: {authorizationRequest.GetLeftPart(UriPartial.Path)}; expected "
                + $"{AuthorizationEndpoint}.");

        return Authorize(Parameters(authorizationRequest), user);
    }

    internal FakeOidcAuthorization Authorize(IReadOnlyDictionary<string, string> request, FakeOidcUser user)
    {
        var redirectUri = ValidateAuthorizationRequest(request);
        var code = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        _codes[code] = new PendingCode(
            user,
            redirectUri,
            request["code_challenge"],
            request.GetValueOrDefault("nonce"),
            (request.GetValueOrDefault("scope") ?? "").Split(' ').Contains("offline_access"),
            request.ContainsKey("max_age") ? _time.GetUtcNow() : null);
        var fields = new Dictionary<string, string>(StringComparer.Ordinal) { ["code"] = code, ["iss"] = _issuer };
        if (request.GetValueOrDefault("state") is { Length: > 0 } state)
            fields["state"] = state;
        return new FakeOidcAuthorization(
            new Uri(redirectUri),
            fields,
            request.GetValueOrDefault("response_mode") == "query" ? "query" : "form_post");
    }

    internal string ValidateAuthorizationRequest(IReadOnlyDictionary<string, string> request)
    {
        if (request.GetValueOrDefault("client_id") != _options.ClientId)
            throw new FakeOidcException($"Unknown client_id '{request.GetValueOrDefault("client_id")}'.");

        var redirectUri = request.GetValueOrDefault("redirect_uri") ?? "";
        if (!IsRegistered(redirectUri, _options.RedirectUris))
            throw new FakeOidcException(
                $"redirect_uri '{redirectUri}' is not registered "
                + $"({FakeOidcProviderOptions.SectionName}:RedirectUris).");

        if (request.GetValueOrDefault("response_type") != "code")
            throw new FakeOidcException("Only response_type=code is supported.");

        if (request.GetValueOrDefault("code_challenge_method") != "S256" || string.IsNullOrEmpty(
            request.GetValueOrDefault("code_challenge")))
            throw new FakeOidcException("PKCE is required: code_challenge with code_challenge_method=S256.");

        return redirectUri;
    }

    /// <summary>The user as the provider knows them from now on: a refresh gives an ID token with their new roles.
    /// </summary>
    /// <param name="user">The user, by <see cref="FakeOidcUser.Id"/>.</param>
    public void ChangeUser(FakeOidcUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        _changedUsers[user.Id] = user;
    }

    /// <summary>Blocks the account: its refresh tokens are refused (<c>invalid_grant</c>).</summary>
    /// <param name="userId">The user's id.</param>
    public void BlockUser(string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        _changedUsers[userId] = null;
    }

    /// <summary>The sessions of a user at the provider, oldest first: the <c>sid</c> of their ID tokens.</summary>
    /// <param name="userId">The user's id.</param>
    /// <returns>The session ids.</returns>
    public IReadOnlyList<string> SessionsOf(string userId) =>
        [.. _sessions.Where(grant => grant.User.Id == userId).Select(grant => grant.SessionId)];

    /// <summary>A signed <c>logout_token</c>, as the provider posts it (Back-Channel Logout).</summary>
    /// <param name="userId">The <c>sub</c>; <see langword="null"/>: none.</param>
    /// <param name="sessionId">The <c>sid</c>, of <see cref="SessionsOf"/>; <see langword="null"/>: every session of
    /// the user.</param>
    /// <returns>The token.</returns>
    public string LogoutToken(string? userId, string? sessionId = null)
    {
        var now = _time.GetUtcNow().ToUnixTimeSeconds();
        var payload = new JsonObject
        {
            ["iss"] = _issuer,
            ["aud"] = _options.ClientId,
            ["iat"] = now,
            ["exp"] = now + 120,
            ["jti"] = Guid.NewGuid().ToString("N"),
            ["events"] = new JsonObject { ["http://schemas.openid.net/event/backchannel-logout"] = new JsonObject() },
        };
        if (userId is not null)
            payload["sub"] = userId;
        if (sessionId is not null)
            payload["sid"] = sessionId;
        return Sign(payload, "logout+jwt");
    }

    /// <summary>The token endpoint: redeems a code once, for the client and redirect URI it was issued to, with the
    /// PKCE verifier; or a refresh token once, for a new one (scope <c>offline_access</c>).</summary>
    /// <param name="form">The form fields of the token request.</param>
    /// <returns>The tokens, or an OAuth error.</returns>
    public FakeOidcTokenResponse Token(IReadOnlyDictionary<string, string> form)
    {
        ArgumentNullException.ThrowIfNull(form);
        LastTokenRequest = form;
        if (form.GetValueOrDefault("client_id") != _options.ClientId
            || (!string.IsNullOrEmpty(
                _options.ClientSecret) && form.GetValueOrDefault("client_secret") != _options.ClientSecret))
            return Error(HttpStatusCode.Unauthorized, "invalid_client");

        if (form.GetValueOrDefault("grant_type") == "refresh_token")
            return Refresh(form.GetValueOrDefault("refresh_token") ?? "");

        if (form.GetValueOrDefault("grant_type") != "authorization_code")
            return Error(HttpStatusCode.BadRequest, "unsupported_grant_type");

        if (!_codes.TryRemove(form.GetValueOrDefault("code") ?? "", out var pending)
            || form.GetValueOrDefault("redirect_uri") != pending.RedirectUri
            || Challenge(form.GetValueOrDefault("code_verifier") ?? "") != pending.CodeChallenge)
            return Error(HttpStatusCode.BadRequest, "invalid_grant");

        var grant = new Grant(pending.User, Guid.NewGuid().ToString("N"), pending.AuthenticatedAt);
        _sessions.Enqueue(grant);
        return Tokens(grant, pending.Nonce, pending.IsOffline);
    }

    /// <summary>The end-session endpoint: where the browser goes after signing out.</summary>
    /// <param name="endSessionRequest">The end-session URL the app redirected the browser to.</param>
    /// <returns>The registered <c>post_logout_redirect_uri</c> with the <c>state</c>, or the issuer without
    /// one.</returns>
    /// <exception cref="FakeOidcException">An unregistered <c>post_logout_redirect_uri</c>.</exception>
    public Uri EndSession(Uri endSessionRequest)
    {
        ArgumentNullException.ThrowIfNull(endSessionRequest);
        var request = Parameters(endSessionRequest);
        if (request.GetValueOrDefault("post_logout_redirect_uri") is not { Length: > 0 } back)
            return new Uri(_issuer + "/");

        if (!IsRegistered(back, _options.PostLogoutRedirectUris))
            throw new FakeOidcException(
                $"post_logout_redirect_uri '{back}' is not registered "
                + $"({FakeOidcProviderOptions.SectionName}:PostLogoutRedirectUris).");

        return new Uri(request.GetValueOrDefault("state") is { Length: > 0 } state
            ? QueryHelpers.AddQueryString(back, "state", state)
            : back);
    }

    /// <summary>
    /// The app's back channel in-process (<c>OpenIdConnectOptions.BackchannelHttpHandler</c>): discovery, JWKS, token.
    /// </summary>
    /// <returns>A handler; the caller disposes it.</returns>
    public HttpMessageHandler CreateBackchannelHandler() => new Backchannel(this);

    /// <inheritdoc />
    public void Dispose() => _key.Dispose();

    internal static IReadOnlyDictionary<string, string> Parameters(Uri request) =>
        QueryHelpers.ParseQuery(request.Query).ToDictionary(
            pair => pair.Key,
            pair => pair.Value.ToString(),
            StringComparer.Ordinal);

    internal static string Json(JsonNode body) => body.ToJsonString(JsonSerializerOptions.Web);

    private static FakeOidcTokenResponse Error(HttpStatusCode status, string error) =>
        new(status, new JsonObject { ["error"] = error });

    // https://*.localhost:7180/x: one label more, nothing else.
    private static bool IsRegistered(string uri, IEnumerable<string> registered) => registered.Any(allowed =>
        allowed == uri
        || (allowed.Split("//*.", 2) is [var scheme, var rest]
            && uri.StartsWith($"{scheme}//", StringComparison.Ordinal)
            && uri.EndsWith($".{rest}", StringComparison.Ordinal)
            && uri.Length > scheme.Length + rest.Length + 3
            && uri[(scheme.Length + 2)..^(rest.Length + 1)].All(c => char.IsAsciiLetterOrDigit(c) || c == '-')));

    private static string Challenge(string verifier) =>
        WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    private FakeOidcTokenResponse Refresh(string refreshToken)
    {
        if (!_grants.TryRemove(refreshToken, out var grant))
            return Error(HttpStatusCode.BadRequest, "invalid_grant");

        if (!_changedUsers.TryGetValue(grant.User.Id, out var user))
            user = grant.User;
        return user is null
            ? Error(HttpStatusCode.BadRequest, "invalid_grant")
            : Tokens(grant with { User = user }, nonce: null, isOffline: true);
    }

    private FakeOidcTokenResponse Tokens(Grant grant, string? nonce, bool isOffline)
    {
        var body = new JsonObject
        {
            ["access_token"] = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)),
            ["token_type"] = "Bearer",
            ["expires_in"] = (int)_options.TokenLifetime.TotalSeconds,
            ["id_token"] = IdToken(grant, nonce),
        };
        if (isOffline)
        {
            var refreshToken = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
            _grants[refreshToken] = grant;
            body["refresh_token"] = refreshToken;
        }

        return new FakeOidcTokenResponse(HttpStatusCode.OK, body);
    }

    private string IdToken(Grant grant, string? nonce)
    {
        var user = grant.User;
        var now = _time.GetUtcNow().ToUnixTimeSeconds();
        var payload = new JsonObject
        {
            ["iss"] = _issuer,
            ["aud"] = _options.ClientId,
            ["sub"] = user.Id,
            ["name"] = user.Name,
            ["preferred_username"] = user.Id,
            ["sid"] = grant.SessionId,
            ["iat"] = now,
            ["nbf"] = now,
            ["exp"] = now + (long)_options.TokenLifetime.TotalSeconds,
        };
        if (!string.IsNullOrEmpty(nonce))
            payload["nonce"] = nonce;
        if (user.Email is not null)
        {
            payload["email"] = user.Email;
            payload["email_verified"] = user.IsEmailVerified;
        }

        if (user.TenantId is { } tenantId)
            payload[_options.TenantClaimType] = tenantId.ToString();
        SetPath(payload, _options.RoleClaimType, new JsonArray([.. user.Roles.Select(role => JsonValue.Create(role))]));
        foreach (var (name, value) in user.Claims ?? [])
        {
            if (!IssuedClaims.Contains(name) && !payload.ContainsKey(name))
                payload[name] = value?.DeepClone();
        }

        // As a real provider: it says when only when it was asked how recent the sign-in must be.
        if (grant.AuthenticatedAt is { } at && !payload.ContainsKey("auth_time"))
            payload["auth_time"] = at.ToUnixTimeSeconds();
        return Sign(payload, "JWT");
    }

    private string Sign(JsonObject payload, string type)
    {
        var header = new JsonObject { ["alg"] = "RS256", ["typ"] = type, ["kid"] = _keyId };
        var signed = $"{Base64Url(header)}.{Base64Url(payload)}";
        var signature =
            _key.SignData(Encoding.ASCII.GetBytes(signed), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{signed}.{WebEncoders.Base64UrlEncode(signature)}";
    }

    private static string Base64Url(JsonObject json) =>
        WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(json.ToJsonString()));

    private static void SetPath(JsonObject payload, string path, JsonNode value)
    {
        var names = path.Split('.');
        var parent = payload;
        foreach (var name in names[..^1])
        {
            if (parent[name] is not JsonObject child)
            {
                child = [];
                parent[name] = child;
            }

            parent = child;
        }

        parent[names[^1]] = value;
    }

    private sealed record PendingCode(
        FakeOidcUser User,
        string RedirectUri,
        string CodeChallenge,
        string? Nonce,
        bool IsOffline,
        DateTimeOffset? AuthenticatedAt
    );

    private sealed record Grant(FakeOidcUser User, string SessionId, DateTimeOffset? AuthenticatedAt);

    private sealed record Persona(
        string? Id,
        string? Name,
        string? Tenant,
        Guid? TenantId,
        IReadOnlyList<string>? Roles,
        string? Email,
        JsonObject? Claims
    );

    private sealed class Backchannel(
        FakeOidcProvider provider
    ) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.GetLeftPart(UriPartial.Path);
            if (url == provider._issuer + "/.well-known/openid-configuration")
                return Ok(provider.Discovery());

            if (url == provider.JwksUri.ToString())
                return Ok(provider.Jwks());

            if (url == provider.TokenEndpoint.ToString() && request.Content is not null)
            {
                var form = QueryHelpers.ParseQuery(await request.Content.ReadAsStringAsync(cancellationToken))
                    .ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
                var token = provider.Token(form);
                return new HttpResponseMessage(token.Status) { Content = JsonContent(token.Body) };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Ok(JsonObject body) =>
            new(HttpStatusCode.OK) { Content = JsonContent(body) };

        private static StringContent JsonContent(JsonObject body) => new(Json(body), Encoding.UTF8, "application/json");
    }
}
