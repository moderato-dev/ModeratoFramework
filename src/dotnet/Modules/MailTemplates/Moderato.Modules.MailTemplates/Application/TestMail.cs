using Moderato.Mail.Abstractions;

namespace Moderato.Modules.MailTemplates.Application;

// The preview, already written: the text it shows is not saved yet, so the send job cannot write it.
internal sealed record TestMail(string Subject, string Text, string Html) : IMailTemplate<TestMail>
{
    public static string Name => "mail-templates.test";

    public static string Description => "An admin sends the preview of a mail to himself.";

    public MailContent Render(MailContext context) => new($"[Test] {Subject}", Text, Html);
}
