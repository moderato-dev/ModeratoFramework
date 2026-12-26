using Moderato.Mail.Abstractions;

namespace Moderato.Modules.Identity.AccountMail;

/// <summary>The mail with the code that proves the address of a user to whom a login is added; too late
/// (10 minutes) is dropped.</summary>
/// <param name="Name">The name of the user.</param>
/// <param name="Code">The code.</param>
public sealed record LoginCodeMail(string Name, string Code) : IMailTemplate<LoginCodeMail>, IMarkdownMail
{
    static string IMailTemplate<LoginCodeMail>.Name => "identity.login-code";

    /// <inheritdoc />
    public static string Description => "Sent when somebody signs in with a new login that has the address of a user.";

    static TimeSpan? IMailTemplate<LoginCodeMail>.LatestSendTime => TimeSpan.FromMinutes(10);

    MarkdownMailText IMarkdownMail.Text(string language) => language switch
    {
        "nl" => new(
            "Je code voor {{ app.name }}",
            "Hallo {{ name }},\n\nJe meldt je op een nieuwe manier aan bij {{ app.name }}. "
            + "Typ deze code op de aanmeldpagina:\n\n**{{ code }}**\n\nDe code werkt 10 minuten.\n\n"
            + "Was jij dit niet? Geef de code aan niemand; dan verandert er niets."),
        "fr" => new(
            "Votre code pour {{ app.name }}",
            "Bonjour {{ name }},\n\nVous vous connectez à {{ app.name }} d’une nouvelle manière. "
            + "Saisissez ce code sur la page de connexion :\n\n**{{ code }}**\n\nLe code est valable 10 minutes.\n\n"
            + "Ce n’était pas vous ? Ne donnez ce code à personne ; rien ne change."),
        "de" => new(
            "Dein Code für {{ app.name }}",
            "Hallo {{ name }},\n\ndu meldest dich auf eine neue Art bei {{ app.name }} an. "
            + "Gib diesen Code auf der Anmeldeseite ein:\n\n**{{ code }}**\n\nDer Code gilt 10 Minuten.\n\n"
            + "Das warst nicht du? Gib den Code niemandem; dann ändert sich nichts."),
        _ => new(
            "Your code for {{ app.name }}",
            "Hello {{ name }},\n\nYou are signing in to {{ app.name }} in a new way. "
            + "Enter this code on the sign-in page:\n\n**{{ code }}**\n\nThe code works for 10 minutes.\n\n"
            + "Was this not you? Give the code to nobody; then nothing changes."),
    };
}

/// <summary>The mail to a user who got one more login.</summary>
/// <param name="Name">The name of the user.</param>
/// <param name="Login">What the new login is called.</param>
public sealed record LoginAddedMail(string Name, string Login) : IMailTemplate<LoginAddedMail>, IMarkdownMail
{
    static string IMailTemplate<LoginAddedMail>.Name => "identity.login-added";

    /// <inheritdoc />
    public static string Description => "Sent to a user who can sign in with one more login.";

    MarkdownMailText IMarkdownMail.Text(string language) => language switch
    {
        "nl" => new(
            "Nieuwe manier om je aan te melden bij {{ app.name }}",
            "Hallo {{ name }},\n\nJe kunt je nu ook met {{ login }} aanmelden bij {{ app.name }}.\n\n"
            + "Was jij dit niet? Neem meteen contact op met de beheerder."),
        "fr" => new(
            "Nouvelle manière de vous connecter à {{ app.name }}",
            "Bonjour {{ name }},\n\nVous pouvez maintenant aussi vous connecter à {{ app.name }} avec {{ login }}.\n\n"
            + "Ce n’était pas vous ? Contactez immédiatement l’administrateur."),
        "de" => new(
            "Neue Art der Anmeldung bei {{ app.name }}",
            "Hallo {{ name }},\n\ndu kannst dich jetzt auch mit {{ login }} bei {{ app.name }} anmelden.\n\n"
            + "Das warst nicht du? Wende dich sofort an den Administrator."),
        _ => new(
            "A new way to sign in to {{ app.name }}",
            "Hello {{ name }},\n\nYou can now also sign in to {{ app.name }} with {{ login }}.\n\n"
            + "Was this not you? Contact the administrator right away."),
    };
}
