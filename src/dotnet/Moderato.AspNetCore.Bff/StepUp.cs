using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.Bff;

// An extra sign-in step. As with the screen lock, the return address says what it is for: it goes along through every
// step and provider. Who changes it gains nothing: every request checks the sign-in again.
internal sealed record StepUp(bool HasSecondStep, TimeSpan? MaxAge)
{
    private const string SecondStepPart = "second-step";
    private const string AgainPart = "again";

    // Null: the return address asks for no extra step.
    public static StepUp? Of(string? target)
    {
        if (target?.StartsWith(BffDefaults.StepUpPath, StringComparison.Ordinal) != true)
            return null;

        var value = target[BffDefaults.StepUpPath.Length..];
        var end = value.IndexOf('&', StringComparison.Ordinal);
        var parts = Uri.UnescapeDataString(end < 0 ? value : value[..end]).Split(',');
        var seconds = parts
            .Select(part => int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var age) ? age : 0)
            .FirstOrDefault(age => age > 0);
        return new StepUp(
            parts.Contains(SecondStepPart),
            seconds > 0 ? TimeSpan.FromSeconds(seconds) : null);
    }

    // The new sign-in must meet every requirement, also those that this one meets.
    public static StepUp For(IReadOnlyCollection<SignInRequirement> requirements) =>
        new(requirements.Any(requirement => requirement.HasSecondStep), requirements.Min(r => r.MaxAge));

    public string ToText()
    {
        string[] parts =
        [
            .. HasSecondStep ? [SecondStepPart] : Array.Empty<string>(),
            .. MaxAge is { } age
                ? [((long)age.TotalSeconds).ToString(CultureInfo.InvariantCulture)]
                : Array.Empty<string>(),
        ];
        return parts.Length == 0 ? AgainPart : string.Join(',', parts);
    }

    // The provider asks for the credentials again, and with max_age it must say when it did.
    public static AuthenticationProperties Mark(AuthenticationProperties state, string target)
    {
        if (Of(target) is not { } stepUp)
            return state;

        state.SetParameter(OpenIdConnectParameterNames.Prompt, OpenIdConnectPrompt.Login);
        if (stepUp.MaxAge is { } maxAge)
            state.SetParameter<TimeSpan?>(OpenIdConnectParameterNames.MaxAge, maxAge);
        return state;
    }
}

// After UseAuthorization: who may not do it at all hears that first.
internal static class SignInRequirementMiddleware
{
    public static async Task CheckAsync(HttpContext context, RequestDelegate next)
    {
        context.Features.Set(CheckedSignIn.Instance);
        if (context.GetEndpoint() is not { } endpoint
            || context.User.Identity?.IsAuthenticated != true
            || endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            await next(context);
            return;
        }

        var services = context.RequestServices;
        var requirements = await services.GetRequiredService<SignInRequirements>().OfRequestAsync(
            context,
            endpoint,
            services.GetRequiredService<IAuthorizationPolicyProvider>());
        if (ProblemWith(context, requirements) is { } problem)
        {
            context.Response.Headers.CacheControl = "no-store";
            await problem.ExecuteAsync(context);
            return;
        }

        await next(context);
    }

    private static IResult? ProblemWith(HttpContext context, IReadOnlyList<SignInRequirement> requirements)
    {
        if (requirements.Count == 0)
            return null;

        if (!SignInProof.IsSession(context.User))
        {
            return Problems.Create(
                StatusCodes.Status403Forbidden,
                BffProblemCodes.SignInInAppRequired,
                "This needs a certain sign-in, which an access token does not have: do it in the app itself.");
        }

        var properties = context.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult?.Properties;
        var now = context.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
        var code = requirements
            .Select(requirement => SignInProof.ProblemWith(requirement, context.User, properties, now))
            .FirstOrDefault(problem => problem is not null);
        if (code is null)
            return null;

        var parameters = new Dictionary<string, object?> { ["stepUp"] = StepUp.For(requirements).ToText() };
        if (requirements.FirstOrDefault(requirement => requirement.Scheme is not null)?.Scheme is { } scheme)
            parameters["scheme"] = scheme;
        return TypedResults.Problem(
            detail: "This needs a stronger or more recent sign-in.",
            statusCode: StatusCodes.Status401Unauthorized,
            extensions: new Dictionary<string, object?> { ["code"] = code, ["parameters"] = parameters });
    }
}
