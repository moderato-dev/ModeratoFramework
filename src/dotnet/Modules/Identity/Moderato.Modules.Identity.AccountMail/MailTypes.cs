using Moderato.Mail.Abstractions;

namespace Moderato.Modules.Identity.AccountMail;

/// <summary>The mail with the link to choose a new password; too late (1 hour) is dropped.</summary>
/// <param name="Name">The name of the user.</param>
/// <param name="Link">The link into the app.</param>
public sealed record ResetPasswordMail(string Name, string Link) : IMailTemplate<ResetPasswordMail>, IMarkdownMail
{
    static string IMailTemplate<ResetPasswordMail>.Name => "identity.reset-password";

    /// <inheritdoc />
    public static string Description => "Sent to a local account that asks to choose a new password.";

    static TimeSpan? IMailTemplate<ResetPasswordMail>.LatestSendTime => TimeSpan.FromHours(1);

    MarkdownMailText IMarkdownMail.Text(string language) => language switch
    {
        "nl" => new(
            "Kies een nieuw wachtwoord voor {{ app.name }}",
            "Hallo {{ name }},\n\nJe vroeg een nieuw wachtwoord aan voor {{ app.name }}.\n\n"
            + "::: button\n[Kies een nieuw wachtwoord]({{ link }})\n:::\n\n"
            + "Heb je dit niet gevraagd? Dan hoef je niets te doen."),
        _ => new(
            "Choose a new password for {{ app.name }}",
            "Hello {{ name }},\n\nYou asked for a new password for {{ app.name }}.\n\n"
            + "::: button\n[Choose a new password]({{ link }})\n:::\n\n"
            + "Did you not ask for this? Then you do not need to do anything."),
    };
}

/// <summary>The mail to the new address with the link that makes it the account's address.</summary>
/// <param name="Name">The name of the user.</param>
/// <param name="Link">The link into the app.</param>
public sealed record ConfirmNewEmailMail(string Name, string Link) : IMailTemplate<ConfirmNewEmailMail>, IMarkdownMail
{
    static string IMailTemplate<ConfirmNewEmailMail>.Name => "identity.confirm-new-email";

    /// <inheritdoc />
    public static string Description => "Sent to the new address of a local account that changes its email address.";

    static TimeSpan? IMailTemplate<ConfirmNewEmailMail>.LatestSendTime => TimeSpan.FromHours(1);

    MarkdownMailText IMarkdownMail.Text(string language) => language switch
    {
        "nl" => new(
            "Bevestig je nieuwe e-mailadres voor {{ app.name }}",
            "Hallo {{ name }},\n\nBevestig dat dit je nieuwe e-mailadres is voor {{ app.name }}.\n\n"
            + "::: button\n[Bevestig e-mailadres]({{ link }})\n:::\n\n"
            + "Heb je dit niet gevraagd? Dan verandert er niets."),
        _ => new(
            "Confirm your new email address for {{ app.name }}",
            "Hello {{ name }},\n\nConfirm that this is your new email address for {{ app.name }}.\n\n"
            + "::: button\n[Confirm email address]({{ link }})\n:::\n\n"
            + "Did you not ask for this? Then nothing changes."),
    };
}
