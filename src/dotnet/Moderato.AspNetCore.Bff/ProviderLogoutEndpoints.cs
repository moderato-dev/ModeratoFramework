using System.Text.Json;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Moderato.AspNetCore.Bff;

// The user signed out at the identity provider, or an administrator did it there: OpenID Connect Back-Channel Logout
// (the provider's server calls) and Front-Channel Logout (a frame in the user's browser, without our Strict cookie).
internal static class ProviderLogoutEndpoints
{
    private const string LogoutEvent = "http://schemas.openid.net/event/backchannel-logout";
    private const string LogoutTokenType = "logout+jwt";
    private const long MaxFormLength = 64 * 1024;
    private static readonly TimeSpan TokenMaxAge = TimeSpan.FromMinutes(5);

    public static void Map(RouteGroupBuilder bff)
    {
        bff.MapPost(BffDefaults.BackChannelLogoutSegment, BackChannelAsync)
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(MaxFormLength));
        bff.MapGet(BffDefaults.FrontChannelLogoutSegment, FrontChannelAsync);
    }

    private static async Task<IResult> BackChannelAsync(
        HttpContext context,
        IOptions<BffOptions> bff,
        IOptionsMonitor<OpenIdConnectOptions> options,
        ProviderSessionStore store,
        TimeProvider time,
        ILoggerFactory logger)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (!bff.Value.HasOpenIdConnect)
            return TypedResults.NotFound();

        var ct = context.RequestAborted;
        var text = context.Request.HasFormContentType
            ? (await context.Request.ReadFormAsync(ct))["logout_token"].ToString()
            : "";
        var (token, problem) = await ValidateAsync(
            text,
            options.Get(BffDefaults.OpenIdConnectScheme),
            time.GetUtcNow(),
            ct);
        if (token is null)
        {
            BffLog.LogoutTokenRefused(logger.CreateLogger(typeof(ProviderLogoutEndpoints)), problem);
            // The answer of the specification.
            return TypedResults.Json(
                new Dictionary<string, string> { ["error"] = "invalid_request" },
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!await store.TryUseLogoutTokenAsync(token.Id, TokenMaxAge * 2, ct))
            return TypedResults.Ok();   // the provider tried again after an answer it did not get

        if (SidOf(token) is { } sid)
            await EndAsync(context, store, ProviderSessions.SessionOf(token.Issuer, sid));
        else
            await store.EndAllOfUserAsync(ProviderSessions.UserOf(token.Issuer, token.Subject), ct);
        return TypedResults.Ok();
    }

    // No signature: nobody can guess the session ID, and an unknown one stores nothing.
    private static async Task<IResult> FrontChannelAsync(
        HttpContext context,
        IOptions<BffOptions> bff,
        IOptionsMonitor<OpenIdConnectOptions> options,
        ProviderSessionStore store,
        string? iss,
        string? sid)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (!bff.Value.HasOpenIdConnect)
            return TypedResults.NotFound();

        var oidc = options.Get(BffDefaults.OpenIdConnectScheme);
        var configuration = await oidc.ConfigurationManager!.GetConfigurationAsync(context.RequestAborted);
        if (string.IsNullOrEmpty(sid) || iss != configuration.Issuer)
            return TypedResults.BadRequest();

        await EndAsync(context, store, ProviderSessions.SessionOf(iss, sid));
        return TypedResults.Content("", "text/html; charset=utf-8");
    }

    private static async Task EndAsync(HttpContext context, ProviderSessionStore store, string providerSession) =>
        await KeptSessions.EndAsync(context, await store.EndAsync(providerSession, context.RequestAborted));

    private static async Task<(JsonWebToken? Token, string Problem)> ValidateAsync(
        string text,
        OpenIdConnectOptions oidc,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (text.Length == 0)
            return (null, "no logout_token");

        var configuration = await oidc.ConfigurationManager!.GetConfigurationAsync(ct);
        var parameters = OpenIdConnectRecheck.ParametersOf(oidc, configuration);
        parameters.ValidTypes = [LogoutTokenType];   // an ID token is no logout token
        // Older tokens have no exp; how old it may be is checked below.
        parameters.LifetimeValidator = (_, expires, _, _) =>
            expires is not { } end || now < new DateTimeOffset(end, TimeSpan.Zero) + parameters.ClockSkew;
        var validated = await new JsonWebTokenHandler().ValidateTokenAsync(text, parameters);
        if (!validated.IsValid || validated.SecurityToken is not JsonWebToken token)
            return (null, validated.Exception?.GetType().Name ?? "not a signed token");

        return ProblemWith(token, now) is { } problem ? (null, problem) : (token, "");
    }

    private static string? ProblemWith(JsonWebToken token, DateTimeOffset now)
    {
        if (!token.TryGetPayloadValue<long>("iat", out var iat)
            || (now - DateTimeOffset.FromUnixTimeSeconds(iat)).Duration() > TokenMaxAge)
            return "iat is missing or not of now";

        if (string.IsNullOrEmpty(token.Id))
            return "no jti";

        if (token.TryGetPayloadValue<object>("nonce", out _))
            return "it has a nonce";

        if (!token.TryGetPayloadValue<JsonElement>("events", out var events)
            || events.ValueKind != JsonValueKind.Object
            || !events.TryGetProperty(LogoutEvent, out _))
            return "no logout event";

        return SidOf(token) is null && string.IsNullOrEmpty(token.Subject) ? "no sid or sub" : null;
    }

    private static string? SidOf(JsonWebToken token) =>
        token.TryGetPayloadValue<string>("sid", out var sid) && sid is { Length: > 0 } ? sid : null;
}
