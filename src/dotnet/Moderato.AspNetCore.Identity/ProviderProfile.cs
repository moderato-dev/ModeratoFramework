using System.Security.Claims;

namespace Moderato.AspNetCore.Identity;

/// <summary>What the identity provider said about the person at a sign-in: the app does not let them change it.</summary>
/// <param name="Name">The name; <see langword="null"/>: the provider gave none.</param>
/// <param name="Email">The e-mail address; <see langword="null"/>: the provider gave none.</param>
/// <param name="IsEmailVerified">The provider confirmed the address.</param>
public sealed record ProviderProfile(string? Name, string? Email, bool IsEmailVerified)
{
    /// <summary>Reads the claims <c>name</c>, <c>email</c> and <c>email_verified</c> (Entra ID:
    /// <c>xms_edov</c>).</summary>
    /// <param name="signIn">The sign-in scheme's principal, such as the claims of the ID token.</param>
    public static ProviderProfile Of(ClaimsPrincipal signIn)
    {
        ArgumentNullException.ThrowIfNull(signIn);
        return new ProviderProfile(
            Value(signIn, "name"),
            Value(signIn, "email"),
            // xms_edov: the owner of the domain verified the address; Entra ID sends no email_verified.
            IsTrue(signIn, "email_verified") || IsTrue(signIn, "xms_edov"));
    }

    private static string? Value(ClaimsPrincipal signIn, string claim) =>
        signIn.FindFirst(claim)?.Value is { } value && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

    private static bool IsTrue(ClaimsPrincipal signIn, string claim) =>
        signIn.FindFirst(claim)?.Value is { } value
        && (value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase));
}
