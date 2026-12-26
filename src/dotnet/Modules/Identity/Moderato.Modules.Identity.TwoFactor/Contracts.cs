using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace Moderato.Modules.Identity.TwoFactor;

/// <summary>The second step of the signed-in user.</summary>
public sealed record OwnTwoFactorResponse
{
    /// <summary>The user signs in with a password of this app; a provider asks its own second step.</summary>
    /// <example>true</example>
    public required bool IsAvailable { get; init; }

    /// <summary>The sign-in asks for a second step after the password.</summary>
    /// <example>true</example>
    public required bool IsOn { get; init; }

    /// <summary>An authenticator app gives the codes.</summary>
    /// <example>true</example>
    public required bool HasAuthenticator { get; init; }

    /// <summary>The recovery codes that still work; empty: the app has no recovery codes.</summary>
    /// <example>10</example>
    public int? RecoveryCodesLeft { get; init; }
}

/// <summary>The password again, before a change of how the user signs in.</summary>
public sealed record ConfirmPasswordRequest
{
    /// <summary>The password of the signed-in user.</summary>
    /// <example>Correct-horse-9</example>
    [Required]
    public required string CurrentPassword { get; init; }
}

/// <summary>The key for a new authenticator app; it counts once a code shows that the app has it.</summary>
public sealed record NewAuthenticatorResponse
{
    /// <summary>The key to type over.</summary>
    /// <example>JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP</example>
    public required string Key { get; init; }

    /// <summary>The address for the QR code.</summary>
    /// <example>otpauth://totp/Shop:ada?secret=JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP&amp;issuer=Shop</example>
    [SuppressMessage("Design", "CA1056", Justification = "Text for the QR code: System.Uri writes it differently.")]
    public required string Uri { get; init; }

    /// <summary>To send back with the first code, within 15 minutes.</summary>
    /// <example>CfDJ8N…</example>
    public required string SetUpToken { get; init; }
}

/// <summary>Starts to use a new authenticator app, instead of the one until now.</summary>
public sealed record SetAuthenticatorRequest
{
    /// <summary>The token of the start.</summary>
    /// <example>CfDJ8N…</example>
    [Required]
    public required string SetUpToken { get; init; }

    /// <summary>The code the authenticator app shows.</summary>
    /// <example>492039</example>
    [Required, MaxLength(16)]
    public required string Code { get; init; }
}

/// <summary>New recovery codes. They are shown this once: the app keeps only their hashes.</summary>
public sealed record RecoveryCodesResponse
{
    /// <summary>The codes; empty: the app has none, or the codes until now still work.</summary>
    /// <example>["k7m2-p9xw-3hqa-t6rd"]</example>
    public required IReadOnlyList<string> RecoveryCodes { get; init; }
}
