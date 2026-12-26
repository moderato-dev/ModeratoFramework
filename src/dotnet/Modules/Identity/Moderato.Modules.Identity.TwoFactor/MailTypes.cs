using Moderato.Mail.Abstractions;

namespace Moderato.Modules.Identity.TwoFactor;

/// <summary>The mail with the code that resets the second step; too late (10 minutes) is dropped.</summary>
/// <param name="Name">The name of the user.</param>
/// <param name="Code">The code to type on the sign-in page.</param>
public sealed record TwoFactorResetCodeMail(
    string Name,
    string Code
) : IMailTemplate<TwoFactorResetCodeMail>,
    IMarkdownMail
{
    static string IMailTemplate<TwoFactorResetCodeMail>.Name => "identity.two-factor-reset-code";

    /// <inheritdoc />
    public static string Description => "Sent to a user who lost the second step and asks to reset it.";

    static TimeSpan? IMailTemplate<TwoFactorResetCodeMail>.LatestSendTime => TimeSpan.FromMinutes(10);

    MarkdownMailText IMarkdownMail.Text(string language) => language switch
    {
        "nl" => new(
            "Je code voor {{ app.name }}",
            "Hallo {{ name }},\n\nJe vroeg om de tweede stap van je aanmelding bij {{ app.name }} te "
            + "resetten. Typ deze code op de aanmeldpagina:\n\n**{{ code }}**\n\nDe code werkt 10 "
            + "minuten. Heb je dit niet gevraagd? Dan kent iemand je wachtwoord: wijzig het nu."),
        "fr" => new(
            "Votre code pour {{ app.name }}",
            "Bonjour {{ name }},\n\nVous avez demandé de réinitialiser la deuxième étape de votre "
            + "connexion à {{ app.name }}. Saisissez ce code sur la page de connexion :\n\n**{{ code "
            + "}}**\n\nIl fonctionne pendant 10 minutes. Vous n’êtes pas à l’origine de cette demande ? "
            + "Quelqu’un connaît votre mot de passe : changez-le maintenant."),
        "de" => new(
            "Dein Code für {{ app.name }}",
            "Hallo {{ name }},\n\ndu möchtest den zweiten Schritt deiner Anmeldung bei {{ app.name }} "
            + "zurücksetzen. Gib diesen Code auf der Anmeldeseite ein:\n\n**{{ code }}**\n\nEr "
            + "funktioniert 10 Minuten. Das warst nicht du? Dann kennt jemand dein Passwort: Ändere es "
            + "jetzt."),
        _ => new(
            "Your code for {{ app.name }}",
            "Hello {{ name }},\n\nYou asked to reset the second step of your sign-in to {{ app.name "
            + "}}. Type this code on the sign-in page:\n\n**{{ code }}**\n\nIt works for 10 minutes. "
            + "Did you not ask for this? Then somebody knows your password: change it now."),
    };
}

/// <summary>Tells a user that the second step was reset, by an administrator or with a code.</summary>
/// <param name="Name">The name of the user.</param>
public sealed record TwoFactorWasResetMail(string Name) : IMailTemplate<TwoFactorWasResetMail>, IMarkdownMail
{
    static string IMailTemplate<TwoFactorWasResetMail>.Name => "identity.two-factor-was-reset";

    /// <inheritdoc />
    public static string Description => "Sent to a user whose second step was reset.";

    MarkdownMailText IMarkdownMail.Text(string language) => language switch
    {
        "nl" => new(
            "De tweede stap van je aanmelding bij {{ app.name }} is gereset",
            "Hallo {{ name }},\n\nDe tweede stap van je aanmelding bij {{ app.name }} is gereset. Je "
            + "bent overal afgemeld. Bij je volgende aanmelding stel je een nieuwe in.\n\nVerwachtte je "
            + "dit niet? Wijzig je wachtwoord en verwittig je beheerder."),
        "fr" => new(
            "La deuxième étape de votre connexion à {{ app.name }} a été réinitialisée",
            "Bonjour {{ name }},\n\nLa deuxième étape de votre connexion à {{ app.name }} a été "
            + "réinitialisée. Vous êtes déconnecté partout. À la prochaine connexion, vous en "
            + "configurez une nouvelle.\n\nVous ne vous y attendiez pas ? Changez votre mot de passe et "
            + "prévenez votre administrateur."),
        "de" => new(
            "Der zweite Schritt deiner Anmeldung bei {{ app.name }} wurde zurückgesetzt",
            "Hallo {{ name }},\n\nder zweite Schritt deiner Anmeldung bei {{ app.name }} wurde "
            + "zurückgesetzt. Du bist überall abgemeldet. Bei der nächsten Anmeldung richtest du einen "
            + "neuen ein.\n\nHast du das nicht erwartet? Ändere dein Passwort und informiere deinen "
            + "Administrator."),
        _ => new(
            "The second step of your sign-in to {{ app.name }} was reset",
            "Hello {{ name }},\n\nThe second step of your sign-in to {{ app.name }} was reset. You "
            + "are signed out everywhere. At your next sign-in you set up a new one.\n\nDid you not "
            + "expect this? Change your password and tell your administrator."),
    };
}
