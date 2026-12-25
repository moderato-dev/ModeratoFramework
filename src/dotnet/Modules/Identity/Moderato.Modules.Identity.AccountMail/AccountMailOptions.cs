namespace Moderato.Modules.Identity.AccountMail;

/// <summary>The pages of the app the links of the mails open; the app adds the token to the query.</summary>
public sealed class AccountMailOptions
{
    /// <summary>The page to choose a new password; receives <c>userId</c> and <c>token</c>.</summary>
    public string ResetPasswordPath { get; set; } = "/reset-password";

    /// <summary>The page that confirms a new address; receives <c>userId</c>, <c>newEmail</c> and
    /// <c>token</c>.</summary>
    public string ConfirmEmailPath { get; set; } = "/confirm-email";
}
