using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.Bff;

// How somebody signed in, kept with the session (ADR-0062). What nobody reported is absent, and meets nothing.
internal static class SignInProof
{
    private const string SecondStepItem = ".moderato.bff.second-step";
    private const string AuthenticatedAtItem = ".moderato.bff.authenticated-at";
    private const string Yes = "1";
    private const string No = "0";

    // RFC 8176: more than one factor.
    private const string MultipleFactors = "mfa";

    public static bool IsSession(ClaimsPrincipal user) =>
        user.Identities.Any(identity => identity is { IsAuthenticated: true }
            && identity.AuthenticationType == BffDefaults.CookieScheme);

    public static void OfApp(AuthenticationProperties properties, bool hasSecondStep, DateTimeOffset now)
    {
        properties.Items[SecondStepItem] = hasSecondStep ? Yes : No;
        SessionLifetime.Write(properties, AuthenticatedAtItem, now);
    }

    public static void OfProvider(AuthenticationProperties properties, ClaimsPrincipal idToken, BffOptions bff)
    {
        var methods = idToken.FindAll("amr").Select(claim => claim.Value).ToList();
        var acr = idToken.FindFirst("acr")?.Value;
        if (methods.Count > 0 || (acr is not null && bff.SecondStepAcrValues.Count > 0))
        {
            var hasSecondStep = methods.Contains(MultipleFactors)
                || (acr is not null && bff.SecondStepAcrValues.Contains(acr));
            properties.Items[SecondStepItem] = hasSecondStep ? Yes : No;
        }

        if (long.TryParse(idToken.FindFirst("auth_time")?.Value, CultureInfo.InvariantCulture, out var seconds)
            && seconds > 0
            && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds())
            SessionLifetime.Write(properties, AuthenticatedAtItem, DateTimeOffset.FromUnixTimeSeconds(seconds));
    }

    // The problem code; null: met.
    public static string? ProblemWith(
        SignInRequirement requirement,
        ClaimsPrincipal session,
        AuthenticationProperties? properties,
        DateTimeOffset now)
    {
        if (requirement.Scheme is { } scheme && session.FindFirst(BffDefaults.SignInSchemeClaimType)?.Value != scheme)
            return BffProblemCodes.OtherSignInRequired;

        if (requirement.HasSecondStep && SecondStepOf(properties) is not Yes and var step)
            return step is null ? BffProblemCodes.SignInNotReported : BffProblemCodes.SecondStepRequired;

        if (requirement.MaxAge is not { } maxAge)
            return null;

        return SessionLifetime.Read(properties, AuthenticatedAtItem) is not { } at
            ? BffProblemCodes.SignInNotReported
            : now - at > maxAge ? BffProblemCodes.RecentSignInRequired : null;
    }

    private static string? SecondStepOf(AuthenticationProperties? properties) =>
        properties?.Items.TryGetValue(SecondStepItem, out var value) == true ? value : null;
}
