using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// Who may sign in through one sign-in scheme (ADR-0036): asked when a login is unknown, decides whether it creates an
/// app user. Built in: <see cref="SignInPolicyKind"/> per scheme in configuration; own logic:
/// <c>UseSignInPolicy&lt;T&gt;(scheme)</c>. A disabled app user is refused whatever the policy.
/// </summary>
public interface ISignInPolicy
{
    /// <summary>Decides on the first sign-in of an unknown login.</summary>
    /// <param name="login">The unknown login.</param>
    /// <param name="signIn">The sign-in scheme's principal.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>Allowed (with the new app user's roles) or refused.</returns>
    ValueTask<SignInDecision> DecideAsync(UserLoginInfo login, ClaimsPrincipal signIn, CancellationToken ct);
}

/// <summary>The decision of an <see cref="ISignInPolicy"/>.</summary>
/// <param name="IsAllowed">Whether the login creates an app user.</param>
/// <param name="Roles">The new app user's roles.</param>
public sealed record SignInDecision(bool IsAllowed, IReadOnlyList<string> Roles)
{
    /// <summary>Refused: no app user, no session.</summary>
    public static SignInDecision Refuse { get; } = new(false, []);

    /// <summary>Allowed: creates the app user with <paramref name="roles"/>.</summary>
    /// <param name="roles">The new app user's roles.</param>
    /// <returns>The decision.</returns>
    public static SignInDecision Allow(params IReadOnlyList<string> roles) => new(true, roles);
}

/// <summary>The built-in sign-in policies (<c>Moderato:Identity:Schemes:&lt;scheme&gt;:SignIn</c>).</summary>
public enum SignInPolicyKind
{
    /// <summary>
    /// Only a known login (a pre-added app user, or one an <see cref="IAppUserResolver"/> finds); others are refused.
    /// The default.
    /// </summary>
    InviteOnly,

    /// <summary>Every unknown login creates an app user with the scheme's <c>DefaultRoles</c>.</summary>
    Open,
}

/// <summary>The configured <see cref="SignInPolicyKind"/> of a scheme.</summary>
internal sealed class ConfiguredSignInPolicy(
    SignInSchemeOptions scheme
) : ISignInPolicy
{
    public ValueTask<SignInDecision> DecideAsync(UserLoginInfo login, ClaimsPrincipal signIn, CancellationToken ct) =>
        ValueTask.FromResult(scheme.SignIn == SignInPolicyKind.Open
            ? SignInDecision.Allow([.. scheme.DefaultRoles])
            : SignInDecision.Refuse);
}
