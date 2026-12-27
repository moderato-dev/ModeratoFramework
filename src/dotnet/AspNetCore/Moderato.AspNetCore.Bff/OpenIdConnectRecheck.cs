using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Moderato.AspNetCore.Bff;

// The refresh token as the question "may this user still sign in?" (ADR-0047): refused = the session is over, a new ID
// token = the roles of now.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class OpenIdConnectRecheck(
    IOptionsMonitor<OpenIdConnectOptions> options,
    ProviderSessionStore store,
    TimeProvider time,
    ILogger<OpenIdConnectRecheck> logger
)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan OtherInstancePause = TimeSpan.FromMilliseconds(250);
    private const int OtherInstanceAttempts = 12;

    // Every other error is about the app or the provider, not about this user.
    private static readonly HashSet<string> Refusals = new(StringComparer.Ordinal)
    {
        "invalid_grant", "interaction_required", "login_required", "consent_required", "account_selection_required",
    };

    // The answer another request or instance already has; null: none since then.
    public async Task<RecheckResult?> AdoptAsync(string sessionId, DateTimeOffset since, CancellationToken ct) =>
        await store.FindTokensAsync(sessionId, ct) is { } tokens && tokens.CheckedAt > since
            ? AnswerOf(tokens)
            : null;

    public async Task<RecheckResult> RunAsync(string sessionId)
    {
        if (await store.FindTokensAsync(sessionId, CancellationToken.None)
            is not { RefreshToken: { } refreshToken } tokens)
            return RecheckResult.Ended;

        var oidc = options.Get(BffDefaults.OpenIdConnectScheme);
        using var timeout = new CancellationTokenSource(Timeout);
        try
        {
            var configuration = await oidc.ConfigurationManager!.GetConfigurationAsync(timeout.Token);
            var (answer, error) = await RefreshAsync(oidc, configuration, refreshToken, timeout.Token);
            if (answer is null)
            {
                if (error is not null && Refusals.Contains(error))
                    return await OfOtherInstanceAsync(sessionId, tokens) ?? Ended(error);

                BffLog.ProviderDidNotAnswer(logger, error, exception: null);
                return RecheckResult.NotNow;
            }

            return await KeepAsync(sessionId, tokens, answer, oidc, configuration);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException
            or InvalidOperationException or IOException or JsonException)
        {
            BffLog.ProviderDidNotAnswer(logger, error: null, exception);
            return RecheckResult.NotNow;
        }
    }

    private static async Task<(JsonElement? Answer, string? Error)> RefreshAsync(
        OpenIdConnectOptions oidc,
        OpenIdConnectConfiguration configuration,
        string refreshToken,
        CancellationToken ct)
    {
        var form = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = oidc.ClientId!,
        };
        if (!string.IsNullOrEmpty(oidc.ClientSecret))
            form["client_secret"] = oidc.ClientSecret;
        using var request = new HttpRequestMessage(HttpMethod.Post, configuration.TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(form),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await oidc.Backchannel.SendAsync(request, ct);
        if ((int)response.StatusCode >= 500)
            return (null, response.StatusCode.ToString());

        var body = JsonElement.Parse(await response.Content.ReadAsStringAsync(ct));
        return response.IsSuccessStatusCode
            ? (body, null)
            : (null, TextOf(body, "error") ?? response.StatusCode.ToString());
    }

    // First the rotated token: whatever is wrong with the rest, the old one no longer works.
    private async Task<RecheckResult> KeepAsync(
        string sessionId,
        ProviderTokens tokens,
        JsonElement? answer,
        OpenIdConnectOptions oidc,
        OpenIdConnectConfiguration configuration)
    {
        var rotated = tokens with
        {
            RefreshToken = TextOf(answer!.Value, "refresh_token") ?? tokens.RefreshToken,
        };
        var kept = rotated with { CheckedAt = time.GetUtcNow() };
        if (TextOf(answer.Value, "id_token") is not { } idToken)
        {
            await store.KeepTokensAsync(sessionId, kept, CancellationToken.None);
            return AnswerOf(kept);   // allowed; the roles stay as they were
        }

        // Not checked yet: another instance would take over the roles of before.
        await store.KeepTokensAsync(sessionId, rotated, CancellationToken.None);
        var validated = await oidc.TokenHandler.ValidateTokenAsync(idToken, ParametersOf(oidc, configuration));
        if (!validated.IsValid)
        {
            BffLog.ProviderDidNotAnswer(logger, "invalid ID token", validated.Exception);
            return RecheckResult.NotNow;
        }

        var signIn = new ClaimsPrincipal(validated.ClaimsIdentity);
        if (ProviderSessions.UserOf(signIn) != tokens.User)
            return Ended("another user");

        await store.KeepTokensAsync(sessionId, kept with { IdToken = idToken }, CancellationToken.None);
        return new RecheckResult(IsEnded: false, kept.CheckedAt, signIn);
    }

    // Two instances asked at once: the token works once, so the slower one is refused although the user is not.
    private async Task<RecheckResult?> OfOtherInstanceAsync(string sessionId, ProviderTokens used)
    {
        var isRotated = false;
        for (var attempt = 0; attempt < OtherInstanceAttempts; attempt++)
        {
            if (await store.FindTokensAsync(sessionId, CancellationToken.None) is not { } tokens)
                return null;

            isRotated = tokens.RefreshToken != used.RefreshToken;
            if (isRotated && tokens.CheckedAt != used.CheckedAt)
                return AnswerOf(tokens);

            await Task.Delay(OtherInstancePause);
        }

        return isRotated ? RecheckResult.NotNow : null;
    }

    public static TokenValidationParameters ParametersOf(
        OpenIdConnectOptions oidc,
        OpenIdConnectConfiguration configuration)
    {
        var parameters = oidc.TokenValidationParameters.Clone();
        parameters.ValidIssuer = configuration.Issuer;
        parameters.IssuerSigningKeys = [.. parameters.IssuerSigningKeys ?? [], .. configuration.SigningKeys];
        // Fetches the keys again when the provider signs with a new one.
        parameters.ConfigurationManager = oidc.ConfigurationManager as BaseConfigurationManager;
        return parameters;
    }

    // Validated by the instance that stored it.
    private static RecheckResult AnswerOf(ProviderTokens tokens) => new(
        IsEnded: false,
        tokens.CheckedAt,
        tokens.IdToken is null
            ? null
            : new ClaimsPrincipal(new ClaimsIdentity(new JsonWebToken(tokens.IdToken).Claims, "refresh")));

    private static string? TextOf(JsonElement body, string name) =>
        body.ValueKind == JsonValueKind.Object
        && body.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    private RecheckResult Ended(string reason)
    {
        BffLog.ProviderRefused(logger, reason);
        return RecheckResult.Ended;
    }
}
