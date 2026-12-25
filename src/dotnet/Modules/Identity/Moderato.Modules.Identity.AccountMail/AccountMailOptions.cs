namespace Moderato.Modules.Identity.AccountMail;

/// <summary>The pages the links of the mails open, by default those of the sign-in bundle; the link has the token in
/// its query.</summary>
public sealed class AccountMailOptions
{
    /// <summary>The page to choose a new password; receives <c>userId</c> and <c>token</c>.</summary>
    public string ResetPasswordPath { get; set; } = "/account/reset-password";

    /// <summary>The page that confirms a new address; receives <c>userId</c>, <c>newEmail</c> and
    /// <c>token</c>.</summary>
    public string ConfirmEmailPath { get; set; } = "/account/confirm-email";
}
