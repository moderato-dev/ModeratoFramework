namespace Moderato.AspNetCore.Endpoints;

/// <summary>What the sign-in behind a session must have been (ADR-0047): on an endpoint or a part of the app with
/// <c>RequireSignIn</c>, on a role or permission with <c>AddModeratoSignInRequirements</c>. Not met: the user gets an
/// extra sign-in step, no refusal. Several requirements: all must be met.</summary>
public sealed record SignInRequirement
{
    /// <summary>A second step: an authenticator app, a passkey, or what the identity provider reports as one.</summary>
    public static SignInRequirement SecondStep { get; } = new() { HasSecondStep = true };

    /// <summary>Whether the sign-in needs a second step.</summary>
    public bool HasSecondStep { get; init; }

    /// <summary>How long ago the user signed in at most; <see langword="null"/>: any time.</summary>
    public TimeSpan? MaxAge { get; init; }

    /// <summary>The sign-in scheme, such as the one of the staff; <see langword="null"/>: any scheme.</summary>
    public string? Scheme { get; init; }

    /// <summary>A sign-in of at most <paramref name="maxAge"/> ago.</summary>
    /// <param name="maxAge">At least a minute: signing in takes time too.</param>
    public static SignInRequirement Recent(TimeSpan maxAge)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAge, TimeSpan.FromMinutes(1));
        return new SignInRequirement { MaxAge = maxAge };
    }

    /// <summary>A sign-in with this scheme.</summary>
    /// <param name="scheme">The name in <c>/bff/schemes</c>.</param>
    public static SignInRequirement With(string scheme)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scheme);
        return new SignInRequirement { Scheme = scheme };
    }
}
