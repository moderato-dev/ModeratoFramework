using System.Diagnostics.CodeAnalysis;

namespace Moderato.Modules.Identity.Passkeys;

/// <summary>How a passkey counts at the sign-in; the app chooses, there is no default.</summary>
[SuppressMessage("Design", "CA1008", Justification = "Zero is no choice, and the app must choose.")]
public enum PasskeyUse
{
    /// <summary>A full sign-in without a password: the device asks for the face, fingerprint or PIN of the user. It
    /// replaces the second step too. The password keeps working next to it.</summary>
    SignIn = 1,

    /// <summary>The second step after the password; needs <c>AddTwoFactor(…)</c>, which has the ways back after a lost
    /// phone.</summary>
    SecondStep = 2,
}
