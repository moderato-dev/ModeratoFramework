namespace Moderato.AspNetCore.Bff;

/// <summary>The <c>code</c> of the BFF's problems (RFC 9457).</summary>
public static class BffProblemCodes
{
    /// <summary>400: the request carries the session cookie but not <c>X-CSRF: 1</c>.</summary>
    public const string CsrfHeaderRequired = "bff.csrf-header-required";

    /// <summary>400: <c>/bff/logout</c> without this session's id (a cross-site logout link).</summary>
    public const string LogoutSessionMismatch = "bff.logout-session-mismatch";

    /// <summary>400: <c>/bff/login?scheme=</c> names no sign-in scheme of the app.</summary>
    public const string UnknownSignInScheme = "bff.unknown-sign-in-scheme";

    /// <summary>400: the sign-in page sent no user name, or a longer one than 256 characters.</summary>
    public const string SignInUserNameRequired = "bff.sign-in-user-name-required";

    /// <summary>
    /// 400: wrong password, unknown user, locked out or not allowed: one code, so nobody learns which accounts
    /// exist.
    /// </summary>
    public const string CredentialsRefused = "bff.credentials-refused";

    /// <summary>400: the passkey is not known, not valid, or its account may not sign in now.</summary>
    public const string PasskeyRefused = "bff.passkey-refused";

    /// <summary>400: the new password does not follow the rules; <c>reasons</c> has Identity's codes.</summary>
    public const string PasswordRefused = "bff.password-refused";

    /// <summary>409: the sign-in is at another step, is over or never started; nothing happened.</summary>
    public const string SignInStepMismatch = "bff.sign-in-step-mismatch";

    /// <summary>
    /// 429: too many local sign-in attempts for this user name or from this client IP; <c>Retry-After</c> says when
    /// the next one may come.
    /// </summary>
    public const string SignInRateLimited = "bff.sign-in-rate-limited";

    /// <summary>401: this needs a sign-in with a second step. <c>parameters.stepUp</c> follows
    /// <see cref="BffDefaults.StepUpPath"/>.</summary>
    public const string SecondStepRequired = "bff.second-step-required";

    /// <summary>401: the sign-in is too long ago.</summary>
    public const string RecentSignInRequired = "bff.recent-sign-in-required";

    /// <summary>401: this needs another way to sign in, <c>parameters.scheme</c>.</summary>
    public const string OtherSignInRequired = "bff.other-sign-in-required";

    /// <summary>401: the identity provider does not say how or when the user signed in.</summary>
    public const string SignInNotReported = "bff.sign-in-not-reported";

    /// <summary>403: an access token cannot do what needs a certain sign-in.</summary>
    public const string SignInInAppRequired = "bff.sign-in-in-app-required";
}
