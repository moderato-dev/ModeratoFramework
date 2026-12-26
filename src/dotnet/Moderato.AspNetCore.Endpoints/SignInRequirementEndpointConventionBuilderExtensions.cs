using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Endpoints that need a stronger or more recent sign-in than the session has.</summary>
public static class SignInRequirementEndpointConventionBuilderExtensions
{
    /// <summary>The endpoint, or every endpoint of the group, needs a sign-in that meets
    /// <paramref name="requirement"/>. Not met: 401 with a <c>bff.…</c> code, and the web app asks for the extra step.
    /// An access token never meets it. Needs the cookie BFF.</summary>
    /// <param name="builder">The endpoint or group.</param>
    /// <param name="requirement">What the sign-in must have been.</param>
    public static TBuilder RequireSignIn<TBuilder>(this TBuilder builder, SignInRequirement requirement)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(requirement);
        return builder.WithMetadata(requirement)
            .RequireAuthorization()
            .AddEndpointFilter(static (context, next) =>
                context.HttpContext.Features.Get<CheckedSignIn>() is not null
                    ? next(context)
                    : throw new InvalidOperationException(
                        "The endpoint needs a certain sign-in, but nothing checked it: add builder.AddModeratoBff() "
                        + "and app.UseModerato()."));
    }

    /// <summary>The endpoint needs a sign-in of at most <paramref name="maxAge"/> ago: for an action such as deleting
    /// an account. As <c>RequireSignIn(SignInRequirement.Recent(maxAge))</c>.</summary>
    /// <param name="builder">The endpoint or group.</param>
    /// <param name="maxAge">At least a minute.</param>
    public static TBuilder RequireRecentSignIn<TBuilder>(this TBuilder builder, TimeSpan maxAge)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireSignIn(SignInRequirement.Recent(maxAge));
}

// On a request whose sign-in was checked: without it an endpoint with a requirement answers nobody.
internal sealed class CheckedSignIn
{
    public static CheckedSignIn Instance { get; } = new();
}

// An authorization requirement about permissions: any one of them is enough.
internal interface IPermissionsRequirement
{
    IReadOnlyList<string> Permissions { get; }
}

// Why an access token does not get a permission: outside an endpoint (a tool of an AI client) the answer says it.
internal sealed class SignInInAppRequiredReason(
    IAuthorizationHandler handler,
    string code
) : AuthorizationFailureReason(handler, "The permission needs a certain sign-in, which an access token does not have.")
{
    public string Code { get; } = code;
}
