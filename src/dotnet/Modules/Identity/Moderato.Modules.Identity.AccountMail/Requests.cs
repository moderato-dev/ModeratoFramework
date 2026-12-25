using System.ComponentModel.DataAnnotations;

namespace Moderato.Modules.Identity.AccountMail;

/// <summary>Asks a mail to choose a new password.</summary>
public sealed record ForgotPasswordRequest
{
    /// <summary>The email address of the local account.</summary>
    /// <example>ada@contoso.test</example>
    [Required, EmailAddress]
    public required string Email { get; init; }
}

/// <summary>Chooses a new password with the link of the mail.</summary>
public sealed record ResetPasswordRequest
{
    /// <summary>The user of the link.</summary>
    public required Guid UserId { get; init; }

    /// <summary>The token of the link.</summary>
    [Required]
    public required string Token { get; init; }

    /// <summary>The new password.</summary>
    [Required]
    public required string NewPassword { get; init; }
}

/// <summary>Asks a mail to the new address; the address changes when its link is opened.</summary>
public sealed record ChangeEmailRequest
{
    /// <summary>The new email address.</summary>
    /// <example>ada@fabrikam.test</example>
    [Required, EmailAddress]
    public required string NewEmail { get; init; }

    /// <summary>The password of the signed-in user.</summary>
    [Required]
    public required string CurrentPassword { get; init; }
}

/// <summary>Makes the new address the account's address with the link of the mail.</summary>
public sealed record ConfirmEmailChangeRequest
{
    /// <summary>The user of the link.</summary>
    public required Guid UserId { get; init; }

    /// <summary>The new email address of the link.</summary>
    [Required, EmailAddress]
    public required string NewEmail { get; init; }

    /// <summary>The token of the link.</summary>
    [Required]
    public required string Token { get; init; }
}
