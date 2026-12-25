using Moderato.Mail.Abstractions;

namespace Moderato.Modules.Identity.AccountMail;

/// <summary>The mail with the link of an invitation.</summary>
/// <param name="InvitedBy">The name of the administrator.</param>
/// <param name="Organisation">The name of the tenant, or of the app.</param>
/// <param name="Link">The link into the app.</param>
/// <param name="ExpiresAt">Until when the link works, as text.</param>
public sealed record InvitationMail(
    string InvitedBy,
    string Organisation,
    string Link,
    string ExpiresAt
) : IMailTemplate<InvitationMail>,
    IMarkdownMail
{
    static string IMailTemplate<InvitationMail>.Name => "identity.invitation";

    /// <inheritdoc />
    public static string Description => "Sent to a person whom an administrator invites.";

    MarkdownMailText IMarkdownMail.Text(string language) => language switch
    {
        "nl" => new(
            "Uitnodiging voor {{ organisation }}",
            "Hallo,\n\n{{ invitedBy }} nodigt je uit voor {{ organisation }}.\n\n"
            + "::: button\n[Uitnodiging aanvaarden]({{ link }})\n:::\n\n"
            + "De link werkt één keer, tot {{ expiresAt }}. Ken je de afzender niet? Dan hoef je niets te doen."),
        "fr" => new(
            "Invitation pour {{ organisation }}",
            "Bonjour,\n\n{{ invitedBy }} vous invite à rejoindre {{ organisation }}.\n\n"
            + "::: button\n[Accepter l’invitation]({{ link }})\n:::\n\n"
            + "Le lien fonctionne une seule fois, jusqu’au {{ expiresAt }}. Vous ne connaissez pas l’expéditeur ? "
            + "Vous n’avez rien à faire."),
        "de" => new(
            "Einladung zu {{ organisation }}",
            "Hallo,\n\n{{ invitedBy }} lädt dich zu {{ organisation }} ein.\n\n"
            + "::: button\n[Einladung annehmen]({{ link }})\n:::\n\n"
            + "Der Link funktioniert einmal, bis {{ expiresAt }}. Du kennst den Absender nicht? "
            + "Dann musst du nichts tun."),
        _ => new(
            "Invitation to {{ organisation }}",
            "Hello,\n\n{{ invitedBy }} invites you to {{ organisation }}.\n\n"
            + "::: button\n[Accept the invitation]({{ link }})\n:::\n\n"
            + "The link works once, until {{ expiresAt }}. Do you not know the sender? "
            + "Then you do not need to do anything."),
    };
}
